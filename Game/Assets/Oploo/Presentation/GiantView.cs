using System.Collections.Generic;
using System.IO;
using UnityEngine;

// Draws Tôntje d'n Reus: the sculpted skin on the joints of GiantPose, his bench as a club,
// the stone, the shock wave and everything one hears and feels of him.
public sealed partial class WatchView
{
    // The figure, the bench and its collider, all from WatermillLook. They leave while he is awake.
    readonly List<GameObject> statue=new();
    Transform giantBody,club,paving,shock;
    readonly Transform[] giantJoints=new Transform[GiantPose.Joints];
    Material giantSkin,shockGlow;
    Texture2D narrow,wide;
    Light giantHeart;
    readonly List<(Transform piece,Vector3 speed,Vector3 spin)> rubble=new();
    float rubbleAge=99,strain;
    Giant.Act giantWas;
    float giantAge,giantSmoke;
    int giantSteps,giantBursts;
    bool giantCracked;
    // How far the ground shakes the picture, 0 to 1.
    internal float Tremor {get;private set;}
    GiantImpact giantImpact;
    internal float GiantPitch => giantImpact.Pitch;

    // A definite first kick even when the background rumble happens to be quiet.
    internal struct GiantImpact
    {
        float power,age;
        float Envelope => power*Mathf.Clamp01(1-age/(.14f+.26f*power));
        internal float Pitch => -1.65f*Envelope*Mathf.Cos(age*42);
        internal void Advance(float dt) => age+=dt;
        internal static float Strength(float power,float distance) => power*Mathf.InverseLerp(27,3,distance);
        internal void Hit(float next)
        {
            if(next<=Envelope) return;
            power=next;
            age=0;
        }
    }

    void BuildGiant()
    {
        giantBody=Group(root,"Tôntje d'n Reus",Vector3.zero);
        // Written by tools/make_giant.py.
        var file=new BinaryReader(new MemoryStream(Resources.Load<TextAsset>("Giant/giant").bytes));
        file.ReadInt32();
        int joints=file.ReadInt32(),points=file.ReadInt32(),corners=file.ReadInt32();
        Vector3 V()=>new(file.ReadSingle(),file.ReadSingle(),file.ReadSingle());
        var bind=new Matrix4x4[joints];
        for(int i=0;i<joints;i++)
        {
            file.ReadInt32();
            var rest=V();
            bind[i]=Matrix4x4.Translate(-rest);
            giantJoints[i]=Group(giantBody,((GiantPose.Joint)i).ToString(),rest);
        }
        var position=new Vector3[points];
        var normal=new Vector3[points];
        var uv=new Vector2[points];
        var weights=new BoneWeight[points];
        for(int i=0;i<points;i++)
        {
            position[i]=V();normal[i]=V();uv[i]=new(file.ReadSingle(),file.ReadSingle());
            ref var w=ref weights[i];
            w.weight0=file.ReadSingle();w.weight1=file.ReadSingle();w.weight2=file.ReadSingle();w.weight3=file.ReadSingle();
            w.boneIndex0=file.ReadByte();w.boneIndex1=file.ReadByte();w.boneIndex2=file.ReadByte();w.boneIndex3=file.ReadByte();
        }
        var index=new int[corners];
        for(int i=0;i<corners;i++) index[i]=file.ReadUInt16();
        var mesh=new Mesh{name="Tôntje d'n Reus"};
        mesh.SetVertices(position);
        mesh.SetNormals(normal);
        mesh.SetUVs(0,uv);
        mesh.boneWeights=weights;
        mesh.bindposes=bind;
        mesh.SetTriangles(index,0);
        mesh.RecalculateTangents();
        mesh.UploadMeshData(true);

        Texture2D Map(string name)=>Resources.Load<Texture2D>("Giant/giant_"+name);
        narrow=Map("glow");wide=Map("glow_wide");
        giantSkin=new Material(Resources.Load<Material>("Giant/Bronze"));
        giantSkin.SetTexture("_BaseMap",Map("albedo"));
        giantSkin.SetTexture("_BumpMap",Map("normal"));
        giantSkin.SetTexture("_MetallicGlossMap",Map("mask"));
        giantSkin.SetTexture("_OcclusionMap",Map("mask"));
        giantSkin.SetTexture("_EmissionMap",narrow);
        var skin=giantBody.gameObject.AddComponent<SkinnedMeshRenderer>();
        skin.sharedMesh=mesh;
        skin.sharedMaterial=giantSkin;
        skin.bones=giantJoints;
        skin.rootBone=giantBody;
        skin.quality=SkinQuality.Bone4;
        // Room for every reach without recomputing bounds.
        skin.localBounds=new Bounds(Vector3.up*2.6f,new Vector3(7,7,7));

        giantHeart=new GameObject("Heart").AddComponent<Light>();
        giantHeart.transform.SetParent(giantBody,false);
        giantHeart.color=new Color(1,.45f,.16f);
        giantHeart.range=8;
        giantHeart.shadows=LightShadows.None;

        var stone=new Material(giantSkin){name="Paving"};
        foreach(var map in new[]{"_BaseMap","_BumpMap","_MetallicGlossMap","_OcclusionMap","_EmissionMap"}) stone.SetTexture(map,null);
        stone.DisableKeyword("_EMISSION");stone.DisableKeyword("_NORMALMAP");
        stone.DisableKeyword("_METALLICSPECGLOSSMAP");stone.DisableKeyword("_OCCLUSIONMAP");
        stone.SetColor("_BaseColor",new Color(.42f,.40f,.37f));
        stone.SetFloat("_Metallic",0);stone.SetFloat("_Smoothness",.12f);
        var slab=Slab();
        Transform Piece(string name,Vector3 size)
        {
            var node=Group(root,name,Vector3.zero);
            node.gameObject.AddComponent<MeshFilter>().sharedMesh=slab;
            node.gameObject.AddComponent<MeshRenderer>().sharedMaterial=stone;
            node.localScale=size;
            node.gameObject.SetActive(false);
            return node;
        }
        paving=Piece("Paving stone",new Vector3(1.0f,.30f,.85f));
        for(int i=0;i<10;i++)
            rubble.Add((Piece("Rubble",new Vector3(.34f,.15f,.26f)*Random.Range(.6f,1.25f)),default,default));

        shock=Group(root,"Shock wave",Vector3.zero);
        shock.gameObject.AddComponent<MeshFilter>().sharedMesh=Ring();
        shockGlow=new Material(Resources.Load<Shader>("OplooSpark"));
        var glow=shock.gameObject.AddComponent<MeshRenderer>();
        glow.sharedMaterial=shockGlow;
        glow.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        shock.gameObject.SetActive(false);
        giantBody.gameObject.SetActive(false);
    }

    // A rough slab of one unit with broken corners.
    static Mesh Slab()
    {
        var at=new List<Vector3>();
        var order=new List<int>();
        const int sides=7;
        Vector3 Rim(int i,float y,float shrink)
        {
            float a=i%sides*Mathf.PI*2/sides,r=(.44f+.09f*Mathf.Sin(i%sides*2.7f))*shrink;
            return new Vector3(Mathf.Cos(a)*r,y,Mathf.Sin(a)*r);
        }
        void Face(params Vector3[] p)
        {
            int first=at.Count;
            at.AddRange(p);
            for(int i=2;i<p.Length;i++) order.AddRange(new[]{first,first+i-1,first+i});
        }
        for(int i=0;i<sides;i++)
        {
            Face(Rim(i,.32f,1),Rim(i+1,.32f,1),Rim(i+1,-.32f,1.04f),Rim(i,-.32f,1.04f));
            Face(Rim(i,.5f,.84f),Rim(i+1,.5f,.84f),Rim(i+1,.32f,1),Rim(i,.32f,1));
            Face(Vector3.up*.5f,Rim(i+1,.5f,.84f),Rim(i,.5f,.84f));
            Face(Vector3.down*.32f,Rim(i,-.32f,1.04f),Rim(i+1,-.32f,1.04f));
        }
        var mesh=new Mesh{name="Slab"};
        mesh.SetVertices(at);
        mesh.SetTriangles(order,0);
        mesh.RecalculateNormals();
        // The rim was laid out clockwise for some faces, so make sure they all look outward.
        var normals=mesh.normals;
        for(int i=0;i<order.Count;i+=3)
        {
            var centre=(at[order[i]]+at[order[i+1]]+at[order[i+2]])/3;
            if(Vector3.Dot(normals[order[i]],centre)<0) (order[i+1],order[i+2])=(order[i+2],order[i+1]);
        }
        mesh.SetTriangles(order,0);
        mesh.RecalculateNormals();
        mesh.UploadMeshData(true);
        return mesh;
    }

    // A ring of radius 1: a low wall as high as one has to jump, and a glow on the ground inside it.
    static Mesh Ring()
    {
        const int steps=72;
        var at=new Vector3[(steps+1)*4];
        var tint=new Color[at.Length];
        var order=new List<int>();
        for(int i=0;i<=steps;i++)
        {
            float a=i*Mathf.PI*2/steps;
            var d=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
            float flicker=.75f+.25f*Mathf.Sin(i%steps*Mathf.PI*2/steps*9);
            at[i*4]=d+Vector3.up*.05f;tint[i*4]=new Color(1,.62f,.26f,.9f*flicker);
            at[i*4+1]=d+Vector3.up*(.30f+.08f*flicker);tint[i*4+1]=new Color(1,.35f,.08f,0);
            at[i*4+2]=d+Vector3.up*.05f;tint[i*4+2]=new Color(1,.55f,.2f,.7f*flicker);
            at[i*4+3]=d*.82f+Vector3.up*.05f;tint[i*4+3]=new Color(1,.3f,.05f,0);
            if(i==steps) break;
            for(int side=0;side<4;side+=2)
            {
                int q=i*4+side;
                order.AddRange(new[]{q,q+1,q+4,q+1,q+5,q+4});
            }
        }
        var mesh=new Mesh{name="Shock ring"};
        mesh.SetVertices(at);
        mesh.SetColors(tint);
        mesh.SetUVs(0,new Vector2[at.Length]);
        mesh.SetTriangles(order,0);
        mesh.UploadMeshData(true);
        return mesh;
    }

    // The bench itself, held near its steel end.
    void MakeClub()
    {
        club=Group(root,"Bench club",Vector3.zero);
        var along=(Watermill.BenchFoot-Watermill.BenchEnd).normalized;
        var back=Quaternion.Inverse(Quaternion.LookRotation(along));
        var grip=Watermill.BenchEnd+along*.45f+Vector3.up*(Watermill.BenchTop*.5f);
        foreach(var part in statue)
        {
            if(!part.name.StartsWith("Watermolen bench")) continue;
            var node=Group(club,part.name,back*-grip);
            node.localRotation=back;
            node.gameObject.AddComponent<MeshFilter>().sharedMesh=part.GetComponent<MeshFilter>().sharedMesh;
            node.gameObject.AddComponent<MeshRenderer>().sharedMaterial=part.GetComponent<MeshRenderer>().sharedMaterial;
        }
    }

    void DrawGiant(NightWatch state)
    {
        var giant=state.giant;
        ref var now=ref giant.now;
        float dt=Time.deltaTime;
        bool gone=now.act==Giant.Act.Bronze || now.act==Giant.Act.Freeze && now.age>=GiantPose.GoneAt;
        bool torn=!gone && (now.act!=Giant.Act.Waking || now.age>=GiantPose.TearAt);
        foreach(var part in statue)
        {
            bool bench=part.name.StartsWith("Watermolen bench");
            bool show=bench?!torn:gone;
            if(part.activeSelf!=show) part.SetActive(show);
        }
        if(giantBody.gameObject.activeSelf==gone) giantBody.gameObject.SetActive(!gone);
        if(club==null) MakeClub();
        bool armed=torn && !now.broken && now.act!=Giant.Act.Freeze;
        if(club.gameObject.activeSelf!=armed) club.gameObject.SetActive(armed);
        DrawStone(giant,now);
        DrawShock(giant);
        DrawRubble(dt);
        Tremor=Mathf.MoveTowards(Tremor,0,dt*1.1f);
        giantImpact.Advance(dt);
        if(!gone)
        {
            giant.Shape(now);
            float grown=Giant.Growth(now);
            giantBody.SetPositionAndRotation(Giant.Feet(now),Quaternion.Euler(0,now.yaw,0));
            giantBody.localScale=Vector3.one*grown;
            for(int i=0;i<GiantPose.Joints;i++)
            {
                giantJoints[i].localPosition=giant.pose.at[i];
                giantJoints[i].localRotation=giant.pose.turn[i];
            }
            if(armed)
            {
                var way=giantBody.rotation*giant.pose.Club;
                var ahead=giantBody.forward;
                club.SetPositionAndRotation(Giant.Place(now,giant.pose.Grip),
                    Quaternion.LookRotation(way,Mathf.Abs(Vector3.Dot(way,ahead))>.96f?Vector3.up:ahead));
            }
            float heat=now.act switch
            {
                Giant.Act.Waking=>Mathf.Clamp01(now.age/GiantPose.GrowAt),
                Giant.Act.Freeze=>1-Mathf.Clamp01(now.age/GiantPose.ColdAt),
                Giant.Act.Dazed=>1.5f,
                _=>1
            };
            heat*=now.broken && now.act!=Giant.Act.Freeze?1.35f+.3f*Mathf.Sin(Time.time*9):1+.18f*Mathf.Sin(Time.time*3.1f);
            if(giantCracked!=now.broken){giantCracked=now.broken;giantSkin.SetTexture("_EmissionMap",now.broken?wide:narrow);}
            giantSkin.SetColor("_EmissionColor",new Color(4.6f,2.7f,1.6f)*heat);
            giantHeart.transform.localPosition=giant.pose.Heart+Vector3.forward*.7f;
            giantHeart.intensity=5*heat*grown;
        }
        GiantEvents(giant,now,dt);
        giantWas=now.act;giantAge=now.age;
    }

    // True in the one frame in which his action passes this moment.
    bool Passed(in Giant.Moment now,Giant.Act act,float at)=>
        now.act==act && now.age>=at && now.age<at+.7f && (giantWas!=act || giantAge<at || giantAge>now.age);
    void Shake(Vector3 at,float strength,bool impact=true)
    {
        float local=GiantImpact.Strength(strength,Vector3.Distance(actor.position,at));
        if(impact) giantImpact.Hit(local);
        Tremor=Mathf.Clamp01(Mathf.Max(Tremor,local));
    }
    void Growl(Vector3 at,float volume,float pitch)
    {
        Carry(bank.Pick("giant_growl"),at,volume,pitch,75);
        Carry(bank.Pick("zombie_voice"),at,volume*.8f,pitch*.8f,75);
    }

    void GiantEvents(Giant giant,in Giant.Moment now,float dt)
    {
        if(giantBursts!=giant.bursts)
        {
            giantBursts=giant.bursts;
            if(giant.Awake)
            {
                Crumble(giant.burstAt,6);
                fx.GroundBlow(giant.burstAt,1.3f);
                Carry(bank.Pick("impact_stone"),giant.burstAt,1,.55f,50);
                Carry(bank.Pick("explosion"),giant.burstAt,.4f,1.25f,50);
                Shake(giant.burstAt,.45f);
            }
        }
        if(!giant.Awake){giantSteps=0;return;}
        var chest=now.position+Vector3.up*(3.4f*Giant.Growth(now));
        int steps=Mathf.FloorToInt(now.travel/(.5f*(now.act==Giant.Act.Charge?GiantPose.RunStride:GiantPose.Stride)));
        if(steps!=giantSteps)
        {
            giantSteps=steps;
            if(now.gait>.3f)
            {
                var foot=now.position+Quaternion.Euler(0,now.yaw,0)*new Vector3(steps%2==0?.5f:-.5f,.05f,.4f);
                if(Wading.Wet(foot)) fx.Splash(foot,true);else fx.FootDust(foot,true);
                Carry(bank.Pick("body_fall"),foot,.8f,.5f+.04f*(steps%3),45);
                Shake(foot,now.act==Giant.Act.Charge?.4f:.2f);
            }
        }
        if(Passed(now,Giant.Act.Waking,.05f))
        {
            Carry(bank.Pick("gate_open"),chest,1,.55f,90);
            Carry(bank.Pick("electric"),chest,.8f,.6f,70);
            Shake(now.position,.5f);
        }
        if(now.act==Giant.Act.Waking && now.age<GiantPose.GrownAt || now.act==Giant.Act.Dazed || now.broken && now.act!=Giant.Act.Freeze)
        {
            // Sparks from the cracks.
            giantSmoke-=dt;
            if(giantSmoke<0)
            {
                giantSmoke=now.act==Giant.Act.Waking?.07f:.16f;
                fx.Ember(chest+Random.insideUnitSphere*(.9f*Giant.Growth(now)),Vector3.up*Random.Range(.6f,1.6f)+Random.insideUnitSphere*.6f,.05f,.9f);
            }
            if(now.act==Giant.Act.Waking) Shake(now.position,.35f,impact:false);
        }
        if(Passed(now,Giant.Act.Waking,GiantPose.GrownAt-.2f)){fx.GroundBlow(now.position,1.4f);Carry(bank.Pick("explosion"),now.position,.6f,.55f,90);Shake(now.position,.8f);}
        if(Passed(now,Giant.Act.Waking,GiantPose.TearAt)){Carry(bank.Pick("board_break"),Giant.Plate,1,.6f,70);fx.GroundBlow(Giant.Plate,.8f);Crumble(Giant.Plate,4);}
        if(Passed(now,Giant.Act.Waking,GiantPose.TearAt+.75f)){Growl(chest,1,.5f);Shake(now.position,.7f);}
        if(Passed(now,Giant.Act.Slam,.25f)) Growl(chest,.7f,.62f);
        if(Passed(now,Giant.Act.Slam,now.broken?GiantPose.PoundAt:GiantPose.SlamAt))
        {
            var at=now.position+Quaternion.Euler(0,now.yaw,0)*Vector3.forward*(now.broken?2.2f:4);
            fx.GroundBlow(at,1.5f);
            Carry(bank.Pick("explosion"),at,.75f,.62f,70);
            Carry(bank.Pick(now.broken?"body_fall":"impact_wood"),at,1,.5f,50);
            Shake(at,1);
        }
        if(Passed(now,Giant.Act.Stone,GiantPose.StoneUp-.1f)){Carry(bank.Pick("impact_stone"),now.position,.9f,.5f,50);fx.GroundBlow(now.position+Quaternion.Euler(0,now.yaw,0)*new Vector3(-.8f,0,1.4f),.5f);}
        if(Passed(now,Giant.Act.Stone,GiantPose.StoneAt-.1f)) Carry(bank.Pick("throw"),chest,1,.5f,50);
        if(Passed(now,Giant.Act.Charge,.1f)) Growl(chest,1,.55f);
        // He scrapes his foot before he runs.
        if(Passed(now,Giant.Act.Charge,.45f) || Passed(now,Giant.Act.Charge,.9f)){fx.FootDust(now.position,true);Carry(bank.Pick("step_gravel"),now.position,1,.5f,45);}
        if(Passed(now,Giant.Act.Dazed,.01f))
        {
            var at=now.position+Quaternion.Euler(0,now.yaw,0)*Vector3.forward+Vector3.up*1.6f;
            fx.PowerSpark(at);
            fx.GroundBlow(now.position,1);
            Carry(bank.Pick("board_break"),at,1,.55f,70);
            Carry(bank.Pick("explosion"),at,.6f,.7f,70);
            Shake(now.position,.9f);
        }
        if(Passed(now,Giant.Act.Dazed,.4f)) Growl(chest,.7f,.42f);
        if(Passed(now,Giant.Act.Stamp,GiantPose.StampAt))
        {
            fx.GroundBlow(now.position+Quaternion.Euler(0,now.yaw,0)*Vector3.forward*.8f,1.3f);
            Carry(bank.Pick("explosion"),now.position,.65f,.7f,60);
            Shake(now.position,.9f);
        }
        if(Passed(now,Giant.Act.Snap,GiantPose.SnapAt))
        {
            Crumble(chest+Vector3.up*.6f,10);
            Carry(bank.Pick("board_break"),chest,1,.5f,80);
            Carry(bank.Pick("board_break"),chest,.9f,.7f,80);
            Shake(now.position,.6f);
        }
        if(Passed(now,Giant.Act.Snap,GiantPose.SnapAt+.4f)){Growl(chest,1,.6f);fx.PowerSpark(chest);}
        if(Passed(now,Giant.Act.Freeze,.05f)) Growl(chest,1,.38f);
        if(Passed(now,Giant.Act.Freeze,GiantPose.ColdAt)){Carry(bank.Pick("gate_open"),chest,.9f,.45f,80);Shake(now.position,.4f);}
        if(Passed(now,Giant.Act.Freeze,GiantPose.GoneAt-.1f)){fx.GroundBlow(now.position,1);Carry(bank.Pick("land"),now.position,.8f,.6f,45);}
    }

    void DrawStone(Giant giant,in Giant.Moment now)
    {
        bool held=now.act==Giant.Act.Stone && now.age>=GiantPose.StoneUp && now.age<GiantPose.StoneAt;
        bool flies=giant.stoneAge>=0 && giant.stoneAge<giant.stoneSpan+.3f;
        if(paving.gameObject.activeSelf!=(held || flies)) paving.gameObject.SetActive(held || flies);
        if(held)
        {
            giant.Shape(now);
            paving.SetPositionAndRotation(Giant.Place(now,giant.pose.at[(int)GiantPose.Joint.HandL]+Vector3.up*.25f),Quaternion.Euler(12,now.yaw,8));
        }
        else if(flies) paving.SetPositionAndRotation(giant.StoneNow,Quaternion.Euler(giant.stoneAge*380,now.yaw,giant.stoneAge*170));
    }
    void DrawShock(Giant giant)
    {
        float radius=Giant.WaveStart+giant.waveAge*Giant.WaveSpeed;
        bool on=giant.waveAge>=0 && radius<Giant.WaveReach;
        if(shock.gameObject.activeSelf!=on) shock.gameObject.SetActive(on);
        if(!on) return;
        shock.position=new Vector3(giant.waveAt.x,.06f,giant.waveAt.z);
        shock.localScale=new Vector3(radius,1,radius);
        shockGlow.SetFloat("_Boost",3.2f*Mathf.Clamp01((Giant.WaveReach-radius)/2.5f));
        strain-=Time.deltaTime;
        if(strain>0) return;
        strain=.05f;
        fx.RingDust(shock.position,radius);
    }

    void Crumble(Vector3 at,int count)
    {
        rubbleAge=0;
        for(int i=0;i<rubble.Count;i++)
        {
            var piece=rubble[i].piece;
            piece.gameObject.SetActive(i<count);
            if(i>=count) continue;
            piece.SetPositionAndRotation(at+Random.insideUnitSphere*.35f,Random.rotation);
            var speed=Random.insideUnitSphere*3.4f;
            speed.y=Random.Range(2.2f,5);
            rubble[i]=(piece,speed,Random.insideUnitSphere*420);
        }
    }
    void DrawRubble(float dt)
    {
        if(rubbleAge>6) return;
        rubbleAge+=dt;
        for(int i=0;i<rubble.Count;i++)
        {
            var (piece,speed,spin)=rubble[i];
            if(!piece.gameObject.activeSelf) continue;
            if(rubbleAge>6){piece.gameObject.SetActive(false);continue;}
            if(speed==Vector3.zero)
            {
                // Sinks away after a while.
                if(rubbleAge>4.5f) piece.position+=Vector3.down*(dt*.15f);
                continue;
            }
            speed.y-=14*dt;
            var p=piece.position+speed*dt;
            if(p.y<.1f)
            {
                p.y=.1f;
                speed=speed.y<-2.5f?new Vector3(speed.x*.5f,-speed.y*.3f,speed.z*.5f):Vector3.zero;
            }
            piece.position=p;
            piece.Rotate(spin*dt,Space.World);
            rubble[i]=(piece,speed,spin);
        }
    }

    // A bullet on bronze: sparks and a dull ring, brighter on the face and the heart.
    float clangAt;
    internal void StrikeBronze(Vector3 point,bool weak)
    {
        LastHitHead=weak;
        fx.BronzeSpark(point,(lens.transform.position-point).normalized,weak);
        if(Time.time-clangAt<.05f) return;
        clangAt=Time.time;
        Carry(bank.Pick(weak?"headshot":"impact_stone"),point,weak?.5f:.42f,weak?.7f:1.35f,40);
    }
}
