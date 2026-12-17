using UnityEngine;

// Reachability audit of the Sint Matthias interior: no cell that can be walked into from the
// nave may lack a walking path back (the CharacterController must never find a pocket).
public static class ChurchAudit
{
    public static int Pockets()
    {
        const float U0=-4,U1=34.5f,V0=-6,V1=6,Step=.25f;
        int nu=Mathf.FloorToInt((U1-U0)/Step)+1, nv=Mathf.FloorToInt((V1-V0)/Step)+1;
        var floor=new float[nu,nv];
        var open=new bool[nu,nv];
        Vector3 P(int i,int j)=>NightWatch.ChurchPoint(U0+i*Step,0,V0+j*Step);
        for(int i=0;i<nu;i++)
        for(int j=0;j<nv;j++)
        {
            var p=P(i,j);
            floor[i,j]=-99;
            if(!Physics.Raycast(p+Vector3.up*1.6f,Vector3.down,out var hit,1.6f,1)) continue;
            float y=hit.point.y;
            if(y<-.4f || y>1.3f) continue;
            floor[i,j]=y;
            open[i,j]=!Physics.CheckCapsule(p+Vector3.up*(y+.36f),p+Vector3.up*(y+1.8f),.32f,1|1<<3);
        }
        int si=Mathf.RoundToInt((10-U0)/Step), sj=Mathf.RoundToInt((0-V0)/Step);
        while(sj>=0 && sj<nv && !open[si,sj]) sj--;
        var reach=new bool[nu,nv];
        var queue=new System.Collections.Generic.Queue<(int,int)>();
        reach[si,sj]=true;queue.Enqueue((si,sj));
        while(queue.Count>0)
        {
            var (i,j)=queue.Dequeue();
            foreach(var (di,dj) in new[]{(1,0),(-1,0),(0,1),(0,-1)})
            {
                int a=i+di,b=j+dj;
                if(a<0||b<0||a>=nu||b>=nv||reach[a,b]||!open[a,b]) continue;
                if(floor[a,b]-floor[i,j]>.31f) continue;
                reach[a,b]=true;queue.Enqueue((a,b));
            }
        }
        var back=new bool[nu,nv];
        back[si,sj]=true;queue.Enqueue((si,sj));
        while(queue.Count>0)
        {
            var (i,j)=queue.Dequeue();
            foreach(var (di,dj) in new[]{(1,0),(-1,0),(0,1),(0,-1)})
            {
                int a=i+di,b=j+dj;
                if(a<0||b<0||a>=nu||b>=nv||back[a,b]||!open[a,b]) continue;
                if(floor[i,j]-floor[a,b]>.31f) continue;
                back[a,b]=true;queue.Enqueue((a,b));
            }
        }
        int pockets=0;
        for(int i=0;i<nu;i++)
        for(int j=0;j<nv;j++)
        {
            if(!reach[i,j] || back[i,j]) continue;
            float u=U0+i*Step, v=V0+j*Step;
            if(u<.9f || u>33.6f || Mathf.Abs(v)>4.7f) continue;
            pockets++;
            if(pockets<=6) Debug.Log($"Church pocket u={u:F2} v={v:F2} floor={floor[i,j]:F2}");
        }
        return pockets;
    }
}
