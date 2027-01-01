Shader "Oploo/Street weathering"
{
    Properties {
        _Noise ("Weather pattern",2D)="gray" {}
        _Contact ("Contact shadows",2D)="black" {}
        _Area ("Scale and offset",Vector)=(1,1,0,0)
        _Kind ("Surface",Float)=0
    }
    SubShader {
        Tags { "Queue"="Geometry+55" "RenderPipeline"="UniversalPipeline" }
        Pass {
            ZWrite Off
            ZTest Equal
            Blend DstColor Zero
            ColorMask RGB
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
            TEXTURE2D(_Contact); SAMPLER(sampler_Contact);
            CBUFFER_START(UnityPerMaterial)
                float4 _Area;
                half _Kind;
            CBUFFER_END
            struct V { float4 clip:SV_POSITION; float3 world:TEXCOORD0; half3 normal:TEXCOORD1; };
            V Vert(float3 p:POSITION,float3 n:NORMAL)
            {
                V o;
                o.clip=TransformObjectToHClip(p);
                o.world=TransformObjectToWorld(p);
                o.normal=TransformObjectToWorldNormal(n);
                return o;
            }
            half Cloud(float2 uv) { return SAMPLE_TEXTURE2D(_Noise,sampler_Noise,uv).r; }
            // Broken seams in surface metres. Fade subpixel cracks into the fog.
            half Fracture(float2 uv)
            {
                float2 cell=uv*.29;
                float shift=(Cloud(uv*.12)-.5)*.24+(Cloud(uv*.65)-.5)*.066;
                float seam=abs(frac(cell.x+.37*cell.y+shift)-.5);
                float aa=max(.001,fwidth(seam));
                return (1-smoothstep(.003,.009+aa,seam))*saturate(.012/aa)
                    *smoothstep(.27,.5,Cloud(uv*.057));
            }
            float _OplooPlain;
            half4 Frag(V i):SV_Target
            {
                float3 p=i.world;
                // Without a graphics card: broad stains and the contact shadows, without cracks.
                UNITY_BRANCH
                if(_OplooPlain>1.5)
                {
                    if(_Kind>1.5)
                    {
                        half stain=Cloud(float2(abs(i.normal.x)>.7?p.z:p.x,p.y)*float2(.37,.026));
                        return half4(lerp(half3(1,1,1),half3(.66,.70,.58),saturate(2*stain-.5)*(1-smoothstep(.1,.7,p.y))),1);
                    }
                    half under=SAMPLE_TEXTURE2D(_Contact,sampler_Contact,p.xz*_Area.xy+_Area.zw).r;
                    half worn=smoothstep(.32,.75,Cloud(p.xz*.17));
                    half3 ground=_Kind>.5?lerp(half3(.80,.80,.74),half3(1.26,1.08,.86),worn):lerp(half3(.94,.99,1.04),half3(.70,.74,.73),worn);
                    return half4(ground*(1-under*.81*saturate(1.5-p.y*3)),1);
                }
                if(_Kind>1.5)
                {
                    float2 wall=float2(abs(i.normal.x)>.7?p.z:p.x,p.y);
                    half rain=Cloud(wall*float2(.37,.026));
                    half patch=Cloud(wall*.144);
                    half splash=1-smoothstep(.04,.32+.43*patch+.22*rain,p.y);
                    half damp=saturate(1.65*rain+.7*patch-.62)*splash;
                    half3 tint=lerp(half3(1,1,1),half3(.52,.61,.48),damp);
                    tint*=1-.76*Fracture(wall);
                    tint=lerp(tint,half3(.33,.51,.26),smoothstep(.57,.81,rain*.5+patch*.65)*saturate(1.3-p.y*.21));
                    return half4(tint*(1+.18*(patch-.45)-.12*rain*saturate(1-p.y*.26)),1);
                }
                half shade=SAMPLE_TEXTURE2D(_Contact,sampler_Contact,p.xz*_Area.xy+_Area.zw).r;
                half patch=Cloud(p.xz*.063);
                half grit=Cloud(p.xz*.86);
                half wear=smoothstep(.32,.85,patch*.62+Cloud(p.zx*.21)*.38+grit*.17);
                half3 tint;
                if(_Kind>.5)
                    tint=lerp(half3(.80,.80,.74),half3(1.26,1.08,.86),wear);
                else
                {
                    half dirt=smoothstep(.38,.88,wear*.65+grit*.48);
                    tint=lerp(half3(.94,.99,1.04),half3(.60,.65,.64),dirt);
                    tint*=.95+.1*grit;
                    tint*=1-.84*max(Fracture(p.xz),Fracture(-p.zx*.72));
                }
                return half4(tint*(1-shade*.81*saturate(1.5-p.y*3)),1);
            }
            ENDHLSL
        }
    }
}
