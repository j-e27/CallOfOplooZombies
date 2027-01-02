using UnityEngine;

public sealed partial class WatchView
{
    // A team mate: the same kind of body as the infected, moved by the same motion capture from the
    // waist down. The arms reach for the weapon, so both hands stay on it through every reload.
    internal sealed class PartnerRig
    {
        const int Side=HollowMesh.Side;
        readonly WatchView v;
        readonly Transform root,body,weapon,frag,previous;
        Vector3 fragAt,previousAt;
        readonly FeedPile feed;
        readonly Transform[] j=new Transform[HollowMesh.Count];
        readonly HollowMesh look;
        readonly HollowAnim anim;
        readonly HollowPose still=new();
        readonly Renderer[] gear;
        Transform model,mod;
        GunAction action;
        int gun=-1,fitting=-1,shots;
        float stepDistance,phase,shotHold,kick,crouch,crawl,sprint,raise,tilt,stab,moving,course,attention,reloaded;
        bool packed,corpse;
        Vector3 last,velocity;
        Corpse fall;
        Vector3 impact;
        float force,impactUntil;
        bool headshot;
        // How far the head looks down, smoothed.
        internal float Tilt=>tilt;
        Vector3 blowAxis;
        float blow;
        // A shot that does not kill still throws the shoulders back.
        internal void Flinch(Vector3 from,bool head)
        {
            var way=Vector3.ProjectOnPlane(root.position-from,Vector3.up).normalized;
            if(way==Vector3.zero) way=-root.forward;
            blowAxis=Vector3.Cross(Vector3.up,way);
            blow=Mathf.Min(1,blow*.5f+(head?.95f:.65f));
        }
        internal bool Fallen=>corpse && body.gameObject.activeInHierarchy && j[HollowMesh.Head].position.y<root.position.y+.65f;

        internal Vector3 Muzzle=>weapon.TransformPoint(v.muzzles[Mathf.Max(0,gun)]);
        internal PartnerRig(WatchView view,Transform root,Color colour,int slot,bool local=false)
        {
            v=view;
            this.root=root;
            last=root.position;
            look=HollowMesh.Survivor(slot);
            body=Group(root,"Survivor",Vector3.zero);
            for(int i=0;i<j.Length;i++)
                j[i]=Group(look.parent[i]<0?body:j[look.parent[i]],Hollow.Names[i],look.local[i]);
            anim=new HollowAnim(body,j,look.parent){look=look};
            var skin=new GameObject("Coat and skin").AddComponent<SkinnedMeshRenderer>();
            skin.transform.SetParent(body,false);
            skin.sharedMesh=look.detail[0];
            skin.sharedMaterials=new[]{look.materials[0],look.materials[1]};
            skin.bones=j;
            skin.rootBone=body;
            skin.quality=SkinQuality.Bone4;
            skin.localBounds=new Bounds(Vector3.up*.9f,new Vector3(2.4f,2.4f,2.8f));
            // The bedroll and the armband carry the colour of the player.
            var pack=GunMesh.Get("pack");
            var dye=new MaterialPropertyBlock();
            dye.SetColor("_BaseColor",colour);
            gear=new Renderer[3];
            for(int i=0;i<3;i++)
            {
                gear[i]=pack.Part(j[i==2?HollowMesh.Upper:HollowMesh.Chest],i==0?"Pack":i==1?"Band":"Armband").GetComponent<Renderer>();
                gear[i].shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;
                if(i>0) gear[i].SetPropertyBlock(dye);
            }
            if(local) return;
            weapon=Group(root,"Weapon",Vector3.zero);
            weapon.localScale=Vector3.one/GunScale;
            frag=Object.Instantiate(v.grenade,root,false);
            previous=Object.Instantiate(v.grenade,root,false);
            feed=new FeedPile(root,(tint,surface)=>Finish(tint,surface,.5f));
        }
        void Equip(OplooParty.Member p)
        {
            if(model) Object.Destroy(model.gameObject);
            if(mod) Object.Destroy(mod.gameObject);
            gun=p.gun;fitting=p.mod;packed=p.packed;
            var worn=v.guns[gun];
            model=worn.Build(weapon,"Model");
            model.localPosition=GunOffset;
            model.localScale=Vector3.one*GunScale;
            action=new GunAction(NightWatch.Catalogue[gun].Key,worn.anchors);
            foreach(var part in model.GetComponentsInChildren<Renderer>(true))
            {
                part.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;
            }
            worn.Dress(model,packed,NightWatch.Catalogue[gun].Wonder);
            if(fitting==0) return;
            mod=Object.Instantiate(v.fittings[fitting],weapon,false);
            // The first-person sight hides its dot while you aim.
            if(mod.Find("Dot") is {} dot) dot.gameObject.SetActive(true);
            mod.gameObject.SetActive(Attach(mod,model,worn,gun,(NightWatch.Mod)fitting));
        }

        // The kill notification and the snapshot marking a player dead can arrive in either order.
        internal void Killed(Vector3 from,int cause,bool head)
        {
            impact=Vector3.ProjectOnPlane(root.position-from,Vector3.up).normalized;
            if(impact==Vector3.zero) impact=-root.forward;
            force=cause==NightWatch.GrenadeKill?5f:cause==NightWatch.KnifeKill?1.6f:head?3.4f:2.6f;
            if(cause==NightWatch.GrenadeKill) impact+=Vector3.up*.55f;
            headshot=head;
            impactUntil=Time.unscaledTime+1;
            if(corpse) ApplyHit();
        }

        void ApplyHit()
        {
            if(force>0 && Time.unscaledTime<=impactUntil) fall.HitPlayer(impact,headshot,force);
            force=0;
        }

        void Collapse(OplooParty.Member p,float dt,bool local)
        {
            if(!corpse)
            {
                float depth=Wading.Depth(root.position);
                if(local || gun<0)
                {
                    body.localPosition=Vector3.down*depth;
                    crouch=(p.pose&128)!=0?1:0;
                    tilt=p.pitch;
                    Legs(0,0,false);
                    Torso();
                }
                fall??=new Corpse();
                fall.BeginPlayer(body,j,look,velocity,depth);
                corpse=true;
                ApplyHit();
            }
            if(!fall.Asleep) fall.Fall(dt);
        }

        // There is no live third-person model in the local player's camera.
        internal void Victim(OplooParty.Member p,Vector3 at,float yaw,bool dead,float dt)
        {
            root.gameObject.SetActive(dead);
            if(!corpse)
            {
                root.SetPositionAndRotation(at,Quaternion.Euler(0,yaw,0));
                if(!dead && dt>0)
                {
                    var step=(at-last)/dt;
                    if(step.sqrMagnitude<150) velocity=Vector3.Lerp(velocity,step,1-Mathf.Exp(-12*dt));
                    else velocity=Vector3.zero;
                }
            }
            last=at;
            if(dead) Collapse(p,dt,true);
            else if(corpse){corpse=false;velocity=Vector3.zero;}
        }

        bool talked,toldDown,toldReload,toldThrow;
        void Talk(OplooParty.Member p)
        {
            bool reloads=p.reload>0;
            if(talked)
            {
                if(p.down && !toldDown) v.Speak(p.slot,"vo_medic",root.position);
                else if(!p.down && toldDown) v.Speak(p.slot,"vo_cover",root.position,.6f);
                if(p.thrown && !toldThrow) v.Speak(p.slot,"vo_grenade",root.position,.8f);
                if(reloads && !toldReload) v.Speak(p.slot,"vo_reload",root.position,.3f);
            }
            talked=true;toldDown=p.down;toldReload=reloads;toldThrow=p.thrown;
        }

        // Carried by the bus, so the legs stand still.
        internal void RideAlong(Vector3 by)=>last+=by;
        internal void Draw(OplooParty.Member p,float dt,bool firstPerson=false,bool enemy=false,bool replay=false)
        {
            Tumble(previous,p.previousThrown,p.previousPos,ref previousAt);
            Tumble(frag,p.thrown,p.fragPos,ref fragAt);
            feed.Draw(p.decoy && !NightWatch.AtBell(p.lurePos),p.lurePos,p.food);
            // A player shot by another lies there until they are back in the match.
            bool lies=v.Contest && p.outOfPlay;
            if(corpse && !lies){crawl=crouch=0;last=root.position;velocity=Vector3.zero;}
            if(!lies) corpse=false;
            body.gameObject.SetActive(!firstPerson && (!p.outOfPlay || lies));
            weapon.gameObject.SetActive(!firstPerson && !p.outOfPlay && !p.unarmed);
            if(lies){Collapse(p,dt,false);return;}
            if(p.outOfPlay){last=root.position;return;}
            if(gun!=p.gun || fitting!=p.mod || packed!=p.packed) Equip(p);
            if(!enemy && !replay) Talk(p);
            dt=Mathf.Min(dt,.066f);
            float Blend(float value,float target,float rate=14)=>Mathf.Lerp(value,target,1-Mathf.Exp(-rate*dt));
            bool prone=p.down;
            crouch=Blend(crouch,(p.pose&128)!=0?1:0,10);
            crawl=Blend(crawl,prone?1:0,8);
            sprint=Blend(sprint,(p.pose&16384)!=0?1:0,9);
            raise=Blend(raise,(p.pose&32)!=0?1:0);
            tilt=Blend(tilt,p.pitch,18);
            stab=Blend(stab,Mathf.Sin(Mathf.PI*Mathf.Clamp01(p.melee)),24);
            kick=Mathf.Max(0,kick-dt*9);
            blow=Mathf.Max(0,blow-dt*4.2f);
            bool fired=shots!=p.shots;
            if(fired){shots=p.shots;kick=1;}

            // How fast, and which way, seen from where the player is looking.
            if(dt>0)
            {
                var step=(root.position-last)/dt;
                step.y=0;
                if(step.sqrMagnitude<150) velocity=Vector3.Lerp(velocity,step,1-Mathf.Exp(-12*dt));
            }
            float travel=Vector3.ProjectOnPlane(root.position-last,Vector3.up).magnitude;
            if(!prone && travel<1 && Mathf.Abs(root.position.y-last.y)<.12f)
            {
                bool running=(p.pose&16384)!=0;
                stepDistance+=travel;
                float length=running?1.55f:1.2f;
                if(stepDistance>=length)
                {
                    stepDistance-=length;
                    if(!replay) v.AudioFootstep(root.position,p.slot,running,true,enemy);
                }
            }
            last=root.position;
            var local=Quaternion.Inverse(root.rotation)*velocity;
            float pace=local.magnitude;
            moving=Blend(moving,Mathf.InverseLerp(.15f,1.1f,pace),12);
            float heading=pace>.2f?Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg:0;
            // Walking backwards plays the stride in reverse.
            bool reverse=Mathf.Abs(heading)>100;
            if(reverse) heading-=180*Mathf.Sign(heading);
            course=Blend(course,Mathf.Clamp(heading,-70,70),9);

            body.localPosition=Vector3.down*Wading.Depth(root.position);
            Legs(dt,pace,reverse);
            Torso();
            Reloading(p,dt);
            Hold(p,dt,fired);
            if(!fired || replay) return;
            var muzzle=Muzzle;
            if(IsBoltGun(gun)) v.fx?.BoltFlash(muzzle,weapon.forward,BoltTint(p.packed));
            else if(!IsWindGun(gun) && NightWatch.Catalogue[gun].Class!=NightWatch.WeaponClass.Crossbow) v.fx?.Muzzle(muzzle,weapon.forward,1,false,null,p.packed?PackTint:null);
            v.PartnerShot(gun,muzzle,weapon.forward,p.packed);
        }

        internal void Explore(Vector3 step,float dt,float motion)
        {
            var local=root.InverseTransformDirection(step);
            float speed=dt>0?Mathf.Min(7,new Vector2(local.x,local.z).magnitude/dt):0;
            moving=dt>0?Mathf.MoveTowards(moving,Mathf.Min(motion,speed/2),dt*7):0;
            sprint=Mathf.MoveTowards(sprint,Mathf.InverseLerp(4,6,speed),dt*6);
            bool backwards=local.z<-.25f*speed*dt;
            float facing=Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg;
            if(backwards) facing=Mathf.DeltaAngle(180,facing);
            course=dt<=0?0:Mathf.MoveTowards(course,speed>.1f?facing:0,dt*480);
            Legs(dt,speed,backwards,true);
            body.localRotation=Quaternion.Euler(0,course*moving,0);
            float swing=Mathf.Sin(phase*Mathf.PI*2)*moving;
            j[HollowMesh.Chest].localRotation=Quaternion.Euler(3+8*sprint,7*swing,0);
            j[HollowMesh.Head].rotation=root.rotation;
            for(int i=0;i<2;i++)
            {
                float side=i*2-1;
                j[HollowMesh.Upper+i*Side].localRotation=Quaternion.Euler(7+side*swing*28,0,side*9);
                j[HollowMesh.Fore+i*Side].localRotation=Quaternion.Euler(-16-46*sprint,0,0);
            }
        }

        void Legs(float dt,float pace,bool reverse,bool exploring=false)
        {
            var clip=HollowMotion.Of(sprint>.5f?HollowMotion.Kind.Sprint:HollowMotion.Kind.Jog)[0];
            float stretch=Mathf.Clamp(pace/(clip.length*look.leg)*.62f,.42f,1.25f);
            phase+=(reverse?-1:1)*dt*pace/(clip.length*look.leg*stretch);
            var pose=anim.pose;
            clip.Sample(phase,false,pose);
            for(int i=0;i<2;i++){pose.foot[i].z*=stretch;pose.foot[i].y*=Mathf.Lerp(.45f,1,stretch);}
            // Standing: weight on both feet, the left one leading.
            float breath=.004f*Mathf.Sin(Time.time*1.9f+shots);
            still.hips=new(0,.955f+breath,0);
            for(int i=0;i<2;i++)
            {
                float s=i*2-1;
                still.foot[i]=exploring?new(s*.12f,0,-s*.035f):new(s*.17f,0,-s*.15f);
                still.turn[HollowMesh.Foot+i*Side]=Quaternion.Euler(0,s*16,0);
            }
            pose.Toward(still,1-moving);
            pose.hips.y-=.34f*crouch;
            pose.hips.z-=.10f*crouch;

            body.localRotation=Quaternion.Euler(0,Mathf.Lerp(18,course,moving)*(1-crawl),0);
            for(int i=0;i<j.Length;i++) j[i].localRotation=Quaternion.identity;
            j[HollowMesh.Pelvis].localRotation=Quaternion.Slerp(Quaternion.Euler(9*crouch,0,0),Quaternion.Euler(84,0,0),crawl);
            pose.hips=Vector3.Lerp(pose.hips,new(0,.085f,-.55f),crawl);
            for(int i=0;i<2;i++)
            {
                int o=i*Side;
                float s=i*2-1,swing=Mathf.Sin(phase*6.2831853f+i*Mathf.PI)*moving;
                for(int k=HollowMesh.Thigh;k<=HollowMesh.Ball;k++) j[k+o].localRotation=pose.turn[k+o];
                void Lie(int joint,Quaternion turn)=>j[joint+o].localRotation=Quaternion.Slerp(j[joint+o].localRotation,turn,crawl);
                Lie(HollowMesh.Thigh,Quaternion.Euler(6-14*Mathf.Max(0,swing),0,s*(10+12*Mathf.Max(0,swing))));
                Lie(HollowMesh.Calf,Quaternion.Euler(6+26*Mathf.Max(0,swing),0,0));
                Lie(HollowMesh.Foot,Quaternion.Euler(60,s*16,0));
            }
            anim.Load();
            anim.PlaceHips(Vector3.zero);
            for(int i=0;i<2;i++)
            {
                var target=pose.foot[i]*look.leg;
                target.y+=look.ankle;
                if(exploring)
                {
                    // Plant the sole flat and allow toe-off only during the passing phase.
                    var foot=anim.j[HollowMesh.Foot+i*Side];
                    float lift=Mathf.Clamp01(pose.foot[i].y*7);
                    foot.rotation=body.rotation*Quaternion.Euler(12*lift,(i*2-1)*4,0);
                    anim.j[HollowMesh.Ball+i*Side].localRotation=Quaternion.identity;
                }
                anim.Leg(i,target,1-crawl);
            }
            anim.Save();
        }

        // The chest is bladed behind the weapon and leans with the aim. The skull keeps looking along it.
        void Torso()
        {
            var facing=root.rotation;
            float bow=Mathf.Lerp(7+4*moving+13*crouch+12*sprint,62,crawl)+tilt*.28f*(1-crawl);
            var chest=facing*Quaternion.Euler(bow,Mathf.Lerp(28,8,Mathf.Max(crawl,sprint)),0);
            var jolt=Quaternion.AngleAxis(17*Mathf.SmoothStep(0,1,blow),blowAxis);
            if(blow>0) chest=jolt*chest;
            for(int k=HollowMesh.Waist;k<=HollowMesh.Chest;k++)
                j[k].rotation=Quaternion.Slerp(j[HollowMesh.Pelvis].rotation,chest,k/3f);
            var eyes=facing*Quaternion.Euler(tilt*.85f,2,-9*raise);
            j[HollowMesh.Neck].rotation=Quaternion.Slerp(j[HollowMesh.Chest].rotation,eyes,.5f);
            j[HollowMesh.Head].rotation=blow>0?jolt*eyes:eyes;
        }

        // Shoulders and eyes go along with the hands, from a recorded reload: down to the pouch and back to the weapon.
        void Reloading(OplooParty.Member p,float dt)
        {
            bool busy=p.reload>0;
            attention=Mathf.MoveTowards(attention,busy?1:0,dt*4.5f);
            if(attention<=0) return;
            if(busy) reloaded=1-Mathf.Clamp01(p.reload);
            float w=Mathf.SmoothStep(0,1,attention)*(1-.6f*crawl);
            var pose=anim.pose;
            HollowMotion.Of(HollowMotion.Kind.Reload)[0].Sample(reloaded,false,pose);
            // A tube takes one shell at a time. Turning away for each of them would be nodding.
            float share=action.feed==GunAction.Feed.Tube?0:w;
            j[HollowMesh.Chest].localRotation*=Quaternion.Slerp(Quaternion.identity,pose.turn[HollowMesh.Chest],share);
            // The game holds the weapon nearer to the middle than the actor did, so the head turns less far.
            float back=share>0?1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.8f,1,reloaded)):1;
            j[HollowMesh.Neck].rotation*=Quaternion.Euler(7*w*back,0,0);
            j[HollowMesh.Head].rotation*=Quaternion.Slerp(Quaternion.identity,pose.turn[HollowMesh.Head],.45f*share)*Quaternion.Euler(17*w*back,0,0);
        }

        void Hold(OplooParty.Member p,float dt,bool fired)
        {
            action.Evaluate(p.reload>0?1-Mathf.Clamp01(p.reload):-1,false,fired,p.shots,dt);
            foreach(var move in action.parts)
            {
                var part=model.Find(move.Key);
                if(!part) continue;
                part.SetLocalPositionAndRotation(move.Value.at,move.Value.turn);
                if(part.gameObject.activeSelf==move.Value.hidden) part.gameObject.SetActive(!move.Value.hidden);
            }
            // From the base of the neck to the trigger, metres.
            var low=action.pistol?new Vector3(.05f,-.13f,.36f):new Vector3(.095f,-.15f,.27f);
            var high=action.pistol?new Vector3(.02f,.085f,.44f):new Vector3(.055f,.085f,.28f);
            // Keep the muzzle on target during hip fire and let reload and melee own the hands.
            shotHold=fired?.24f:Mathf.Max(0,shotHold-dt);
            float carry=p.reload>0 || p.melee>0?0:(1-raise)*(1-crawl)*(1-Mathf.SmoothStep(0,1,shotHold/.14f));
            var at=Vector3.Lerp(low,high,Mathf.Max(raise,crawl*.8f));
            at=Vector3.Lerp(at,action.pistol?new Vector3(.12f,-.26f,.26f):new Vector3(.10f,-.23f,.24f),sprint*carry);
            var aim=root.rotation*Quaternion.Euler(tilt,0,0);
            var ready=Quaternion.Euler((action.pistol?23:16)*carry,-5*carry,0);
            var running=action.pistol?Quaternion.Euler(24,-29,16):Quaternion.Euler(-22,-35,10);
            var turn=aim*Quaternion.Slerp(ready,running,sprint*carry)
                *Quaternion.Euler(-5*kick,0,0)*Quaternion.Euler(action.tilt);
            at+=new Vector3(0,.01f*kick,.20f*stab-.035f*kick)+action.shift;
            var trigger=j[HollowMesh.Neck].position+aim*at;
            weapon.SetPositionAndRotation(trigger-turn*GunOffset/GunScale,turn);
            Arm(0,action.left,trigger,turn);
            Arm(1,action.right,trigger,turn);
        }

        // Shoulder, elbow and wrist for a hand that is already in place on the weapon.
        void Arm(int i,HandPose grip,Vector3 trigger,Quaternion turn)
        {
            int o=i*Side;
            float s=i*2-1;
            Transform upper=j[HollowMesh.Upper+o],fore=j[HollowMesh.Fore+o],hand=j[HollowMesh.Hand+o];
            Vector3 a=upper.position,goal=trigger+turn*grip.at;
            float first=look.local[HollowMesh.Fore+o].magnitude,second=look.local[HollowMesh.Hand+o].magnitude;
            // The shoulder follows an arm that is nearly straight.
            var toward=goal-a;
            float want=toward.magnitude;
            float slack=want-(first+second)*.97f;
            if(slack>0)
            {
                var collar=j[HollowMesh.Collar+o];
                var from=a-collar.position;
                collar.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(from,toward),Mathf.Min(.45f,slack*5))*collar.rotation;
                a=upper.position;
                toward=goal-a;
                want=toward.magnitude;
            }
            float reach=Mathf.Clamp(want,.12f,(first+second)*.998f);
            var line=toward/Mathf.Max(want,1e-4f);
            // Elbows hang down and a little out.
            var pole=root.rotation*new Vector3(s*Mathf.Lerp(.55f,1.1f,crawl),-1,-.15f);
            pole=(pole-line*Vector3.Dot(pole,line)).normalized;
            float along=(first*first-second*second+reach*reach)/(2*reach);
            var elbow=a+line*along+pole*Mathf.Sqrt(Mathf.Max(0,first*first-along*along));
            var wrist=a+line*reach;
            Quaternion Limb(Vector3 bone,Vector3 front)=>Quaternion.LookRotation(front-bone*Vector3.Dot(front,bone),-bone);
            upper.rotation=Limb((elbow-a).normalized,-pole);
            // A hand in this rig points down with its back outwards. On the weapon +Z runs along the hand and +Y out of its back.
            var held=turn*grip.turn*Quaternion.Inverse(Quaternion.LookRotation(Vector3.down,Vector3.right*s));
            var bone=(wrist-elbow).normalized;
            fore.rotation=Limb(bone,(held*Vector3.forward).normalized*.7f-pole*.6f);
            hand.rotation=held;
        }
    }
}
