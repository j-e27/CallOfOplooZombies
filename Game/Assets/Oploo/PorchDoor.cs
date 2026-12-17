using UnityEngine;

// A visual swing door. The static jambs define the passable opening.
public sealed class PorchDoor : MonoBehaviour
{
    VillageWalk walker;
    bool survival,unlocked;
    void Start() => walker=FindAnyObjectByType<VillageWalk>();
    void Update()
    {
        if(!survival) Swing(walker.transform.position,Time.deltaTime);
    }

    // The top half stays clear for infected vaults during survival.
    public void SetAccess(bool inSurvival,bool paid)
    {
        if(survival==inSurvival && unlocked==paid) return;
        survival=inSurvival;
        unlocked=paid;
        transform.localScale=new Vector3(1,survival?.43f:1,1);
        transform.localRotation=Quaternion.Euler(0,unlocked?-100:0,0);
    }

    public void Swing(Vector3 position,float dt)
    {
        Vector3 d=position-transform.position;
        bool near=Mathf.Abs(d.x)<3.6f && Mathf.Abs(d.z)<2.7f;
        transform.localRotation=Quaternion.RotateTowards(transform.localRotation,
            Quaternion.Euler(0,near?100:0,0),300*dt);
    }
}
