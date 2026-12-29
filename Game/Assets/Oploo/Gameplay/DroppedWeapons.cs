using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public sealed partial class NightWatch
{
    [System.Serializable]
    internal struct GroundGun
    {
        public Vector3 point;
        public float yaw,left;
        public int gun,ammo,reserve;
        public Mod mod;
    }
    internal const int DropLimit=8;
    internal readonly List<GroundGun> drops=new(DropLimit);

    void AgeDrops(float dt)
    {
        for(int i=drops.Count-1;i>=0;i--)
        {
            var item=drops[i];
            item.left-=dt;
            if(item.left<=0) drops.RemoveAt(i);
            else drops[i]=item;
        }
    }
    GroundGun GroundWeapon(Vector3 point)=>new(){
        point=point,yaw=me.yaw,gun=GunIndex,mod=Fitted,ammo=Ammo,reserve=Reserve,left=22
    };
    void DropWeapon(NightWatch victim)
    {
        var point=victim.me.position;
        if(Physics.Raycast(point+Vector3.up*.6f,Vector3.down,out var hit,6,1,QueryTriggerInteraction.Ignore))
            point=hit.point;
        if(drops.Count==DropLimit) drops.RemoveAt(0);
        drops.Add(victim.GroundWeapon(point));
    }
    internal int NearbyGun(Vector3 at)
    {
        float distance=2.1f*2.1f;
        int choice=-1;
        for(int i=drops.Count-1;i>=0;i--)
        {
            var point=drops[i].point;
            float d=(point-at).sqrMagnitude;
            if(d>=distance || Mathf.Abs(at.y-point.y)>1.1f ||
               Physics.Linecast(at+Vector3.up*.85f,point+Vector3.up*.12f,1,QueryTriggerInteraction.Ignore)) continue;
            distance=d;choice=i;
        }
        return choice;
    }
    bool Exchange(NightWatch player,Vector3 at)
    {
        if(player.Cooking || player.MeleeTime>0 || Mode==Contest.GunGame) return false;
        int index=NearbyGun(at);
        if(index<0) return false;
        var item=drops[index];
        drops[index]=player.GroundWeapon(item.point);
        player.HeldGun=(Catalogue[item.gun],false,item.mod,item.ammo,item.reserve);
        player.Reload=0;player.burst=0;player.NameTime=2.5f;
        player.Kick=Vector2.zero;
        player.ChangeWeapon();
        if(player.Ammo==0 && player.Reserve>0) player.BeginReload();
        return true;
    }
    // Only the host needs ammunition and expiry. The held gun travels in the next player frame.
    void WriteDrops(FastBufferWriter w)
    {
        w.WriteValueSafe((byte)drops.Count);
        foreach(var item in drops)
        {
            Put(w,item.point);
            w.WriteValueSafe((byte)item.gun);w.WriteValueSafe((byte)item.mod);
            w.WriteValueSafe((byte)(Mathf.Repeat(item.yaw,360)*256/360));
        }
    }
    void ReadDrops(FastBufferReader r)
    {
        drops.Clear();
        r.ReadValueSafe(out byte count);
        for(int i=0;i<count;i++)
        {
            var point=Get(r);
            r.ReadValueSafe(out byte gun);r.ReadValueSafe(out byte mod);r.ReadValueSafe(out byte angle);
            if(gun<Catalogue.Length && mod<=(int)Mod.Zoom && drops.Count<DropLimit)
                drops.Add(new GroundGun{point=point,gun=gun,mod=(Mod)mod,yaw=angle*360f/256});
        }
    }
}

public sealed partial class WatchView
{
    readonly (Transform root,int gun,NightWatch.Mod mod)[] groundModels=new (Transform,int,NightWatch.Mod)[NightWatch.DropLimit];
    void DrawDrops(NightWatch state,bool hidden)
    {
        for(int i=0;i<groundModels.Length;i++)
        {
            ref var entry=ref groundModels[i];
            if(hidden || i>=state.drops.Count)
            {
                if(entry.root) entry.root.gameObject.SetActive(false);
                continue;
            }
            var item=state.drops[i];
            var mesh=guns[item.gun];
            if(!entry.root || entry.gun!=item.gun || entry.mod!=item.mod)
            {
                if(entry.root) Object.Destroy(entry.root.gameObject);
                entry=(Group(root,"Dropped weapon",Vector3.zero),item.gun,item.mod);
                var model=mesh.Build(entry.root,"Gun");
                model.localPosition=-mesh.bounds.center;
                mesh.Dress(model,false,NightWatch.Catalogue[item.gun].Wonder);
                if(item.mod!=NightWatch.Mod.None)
                {
                    var fitting=BuildFitting(model,item.mod);
                    fitting.gameObject.SetActive(Attach(fitting,model,mesh,item.gun,item.mod));
                }
            }
            entry.root.gameObject.SetActive(true);
            entry.root.SetPositionAndRotation(item.point+Vector3.up*(mesh.bounds.extents.x+.015f),Quaternion.Euler(0,item.yaw,90));
        }
    }
}
