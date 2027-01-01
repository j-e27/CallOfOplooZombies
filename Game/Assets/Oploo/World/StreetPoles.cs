using UnityEngine;

// Two street lamps that lean over the shortened Grotestraat in Survival: at the junction and on the way to the mill.
// Rainfall moves its lights here.
public sealed partial class WatchView
{
    static (Vector3 foot,float yaw,float lean,Vector3 bulb)[] streetLamps;
    // Not at start-up: the line of the street is in another file.
    internal static (Vector3 foot,float yaw,float lean,Vector3 bulb)[] StreetLamps=>streetLamps??=MakeStreetLamps();
    internal static GameObject StreetPoles;

    static (Vector3,float,float,Vector3)[] MakeStreetLamps()
    {
        (Vector3 foot,float yaw,float lean,Vector3 bulb) At(float z,float side,float lean)
        {
            // Behind the kerb, with the arm over the road.
            var foot=new Vector3(GrotestraatX(z)+side*3.55f,0,z);
            float yaw=side>0?-90:90;
            return (foot,yaw,lean,foot+Quaternion.Euler(0,yaw,0)*Quaternion.Euler(lean,0,0)*new Vector3(0,4.42f,1.34f));
        }
        return new[]{At(-33.2f,1,9),At(-51.5f,-1,4)};
    }

    void BuildStreetPoles(Transform detail)
    {
        Material Surface(string name)=>detail.Find(name).GetComponent<MeshRenderer>().sharedMaterial;
        var all=Group(lookRoot,"Survival street lamps",Vector3.zero);
        StreetPoles=all.gameObject;
        foreach(var (foot,yaw,lean,_) in StreetLamps)
        {
            var post=Group(all,"Leaning street lamp",foot);
            post.localRotation=Quaternion.Euler(0,yaw,0)*Quaternion.Euler(lean,0,0);
            HouseMesh iron=new(),head=new();
            iron.Tube(new(0,-.3f,0),new(0,.9f,0),.095f,.085f,10);
            iron.Tube(new(0,.9f,0),new(0,4.5f,0),.062f,.045f,10);
            iron.Tube(new(0,4.47f,-.03f),new(0,4.58f,1.08f),.032f,.028f,8);
            iron.Box(new(0,4.58f,1.32f),new(.24f,.11f,.62f));
            head.Box(new(0,4.515f,1.34f),new(.17f,.025f,.46f));
            iron.Attach(post,"Lamp post",Surface("Graphite"));
            head.Attach(post,"Lamp glass",Surface("Amber"));
            // Only players walk into it. The horde keeps its route.
            var block=Group(post,"Lamp post block",new(0,1.2f,0));
            block.gameObject.layer=3;
            block.gameObject.AddComponent<BoxCollider>().size=new(.17f,2.4f,.17f);
        }
        StreetPoles.SetActive(CompactVillage.Active);
    }
}
