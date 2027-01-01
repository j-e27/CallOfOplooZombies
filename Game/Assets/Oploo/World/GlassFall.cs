using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Pieces of glass that fall out of a broken window. Large ones break again on the ground, and they all
// stay there until newer ones need their place. One mesh, which only changes while something moves.
internal sealed class GlassFall
{
    struct Piece
    {
        public Vector3 at,speed,axis;
        public Quaternion turn;
        public float spin,size,floor,wall,shape,age;
        public Vector3 away;
        public bool rests;
    }
    const int Most=420,Corners=5,Points=Corners*2+1;
    readonly List<Piece> pieces=new(Most);
    readonly Vector3[] at=new Vector3[Most*Points],facing=new Vector3[Most*Points];
    readonly Vector4[] edge=new Vector4[Most*Points],kind=new Vector4[Most*Points];
    readonly Mesh mesh;
    readonly GameObject node;
    int next,moving;
    // Of the window that breaks now: the ground in front of it and behind it.
    float front,rear;
    Vector3 middle;

    internal GlassFall(Material material)
    {
        mesh=new Mesh{name="Fallen glass"};
        mesh.MarkDynamic();
        node=new GameObject("Fallen glass");
        node.AddComponent<MeshFilter>().sharedMesh=mesh;
        var painter=node.AddComponent<MeshRenderer>();
        painter.sharedMaterial=material;
        painter.shadowCastingMode=ShadowCastingMode.Off;
        painter.receiveShadows=false;
        // An inner ring without an edge and an outer one with it.
        var triangles=new int[Most*Corners*9];
        int n=0;
        for(int i=0;i<Most;i++)
            for(int k=0;k<Corners;k++)
            {
                int o=i*Points,a=o+1+k,b=o+1+(k+1)%Corners,c=a+Corners,d=b+Corners;
                foreach(int v in new[]{o,a,b,a,c,d,a,d,b}) triangles[n++]=v;
            }
        for(int i=0;i<at.Length;i++)
        {
            edge[i]=new(i%Points>Corners?1:i%Points==0?0:.8f,1,0,0);
            kind[i]=new(2,0,0,0);
        }
        mesh.SetVertices(at);
        mesh.SetNormals(facing);
        mesh.SetUVs(0,edge);
        mesh.SetUVs(3,kind);
        mesh.SetTriangles(triangles,0);
        node.SetActive(false);
    }
    internal void Clear()
    {
        pieces.Clear();
        next=moving=0;
        if(node) node.SetActive(false);
        System.Array.Clear(at,0,at.Length);
    }
    internal void Aim(Vector3 from,Vector3 normal,bool both)
    {
        middle=from;
        // Bullets hit the ground at zero, but the paving along the houses is drawn higher.
        const float paving=.11f;
        float Ground(Vector3 p)
        {
            if(!NightWatch.ShotCast(p,Vector3.down,out var hit,14)) return p.y-14;
            return Mathf.Abs(hit.point.y)<.05f && !NightWatch.ShotCast(p,Vector3.up,out _,14)?paving:hit.point.y;
        }
        front=Ground(from+normal*.35f);
        rear=both?Ground(from-normal*.35f):front;
    }
    internal void Add(Vector3 from,Vector3 normal,Vector3 right,Vector3 rise,float size,bool behind)
    {
        var away=behind?-normal:normal;
        // Most just drop along the wall, and a few jump out.
        float jump=Random.value;
        Put(new Piece
        {
            at=from+away*.03f,
            speed=away*(.25f+1.7f*jump*jump)+right*Random.Range(-.45f,.45f)+rise*Random.Range(-.3f,.5f),
            turn=Quaternion.LookRotation(away,rise)*Quaternion.Euler(0,0,Random.value*360),
            axis=Random.onUnitSphere,spin=Random.Range(60f,420f),
            size=size,shape=Random.value*100,floor=behind?rear:front,
            away=away,wall=Vector3.Dot(middle,away)+.02f
        });
    }
    void Put(Piece piece)
    {
        if(pieces.Count<Most) pieces.Add(piece);
        else
        {
            pieces[next]=piece;
            next=(next+1)%Most;
        }
        moving=1;
    }
    internal void Tick(float dt)
    {
        if(moving==0 || !node) return;
        dt=Mathf.Min(dt,.05f);
        moving=0;
        int count=pieces.Count;
        for(int i=0;i<count;i++)
        {
            var p=pieces[i];
            if(p.rests) continue;
            moving++;
            p.age+=dt;
            p.speed+=Vector3.down*(9.81f*dt);
            p.at+=p.speed*dt;
            // It cannot fall back through the wall.
            float inside=p.wall-Vector3.Dot(p.at,p.away);
            if(inside>0) p.at+=p.away*inside;
            p.turn=Quaternion.AngleAxis(p.spin*dt,p.axis)*p.turn;
            if(p.at.y<=p.floor+.012f || p.age>6)
            {
                if(p.size>.075f && p.speed.y<-2.2f)
                {
                    // It breaks again, and the pieces slide apart.
                    for(int k=0;k<2;k++)
                    {
                        var side=Random.insideUnitCircle*1.1f;
                        var part=p;
                        part.size=p.size*Random.Range(.3f,.55f);
                        part.at=new(p.at.x,p.floor+.03f,p.at.z);
                        part.speed=new(side.x,Random.Range(.4f,1.3f),side.y);
                        part.shape=Random.value*100;
                        part.spin=Random.Range(200f,700f);
                        Put(part);
                    }
                    p.size*=.55f;
                }
                p.rests=true;
                p.at.y=p.floor+.008f+.012f*Mathf.Repeat(p.shape,1);
                // Almost flat on the ground.
                p.turn=Quaternion.Euler(90+Random.Range(-7f,7f),Random.value*360,Random.Range(-7f,7f));
            }
            pieces[i]=p;
        }
        Build();
    }
    void Build()
    {
        var box=new Bounds(pieces[0].at,Vector3.zero);
        for(int i=0;i<pieces.Count;i++)
        {
            var p=pieces[i];
            box.Encapsulate(p.at);
            int o=i*Points;
            var normal=p.turn*Vector3.forward;
            at[o]=p.at;
            facing[o]=normal;
            for(int k=0;k<Corners;k++)
            {
                // Long, sharp pieces as well as blunt ones.
                float turn=(k+.7f*Mathf.PerlinNoise(p.shape+k*3.7f,.5f))*Mathf.PI*2/Corners;
                float far=p.size*(.35f+.75f*Mathf.Repeat(p.shape*(k+1.37f)*7.13f,1));
                var corner=p.turn*new Vector3(Mathf.Cos(turn)*far*(.45f+.4f*Mathf.Repeat(p.shape*3.1f,1)),Mathf.Sin(turn)*far,0);
                at[o+1+k]=p.at+corner*.8f;
                at[o+1+k+Corners]=p.at+corner;
                facing[o+1+k]=facing[o+1+k+Corners]=normal;
            }
        }
        box.Expand(.6f);
        mesh.SetVertices(at);
        mesh.SetNormals(facing);
        mesh.bounds=box;
        if(!node.activeSelf) node.SetActive(true);
    }
}
