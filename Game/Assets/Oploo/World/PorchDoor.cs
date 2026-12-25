using UnityEngine;

// A visual swing door. The static jambs define the passable opening.
// It is a half door: in survival the upper leaf stands open and only the lower one is locked.
public sealed class PorchDoor : MonoBehaviour
{
    // The leaves as BuildEntrance makes them. The upper one hangs beside this object, not under it.
    internal GameObject whole,lower,upper;
    VillageWalk walker;
    bool survival,unlocked;
    void Start() => walker=FindAnyObjectByType<VillageWalk>();
    void Update()
    {
        if(!survival) Swing(walker.transform.position,Time.deltaTime);
        // The hinge turns at once, and the leaf follows it.
        else if(lower!=null) lower.transform.localRotation=Quaternion.RotateTowards(lower.transform.localRotation,Quaternion.identity,130*Time.deltaTime);
    }

    // The top half stays clear for infected vaults during survival.
    public void SetAccess(bool inSurvival,bool paid)
    {
        if(survival==inSurvival && unlocked==paid) return;
        survival=inSurvival;
        unlocked=paid;
        transform.localRotation=Quaternion.Euler(0,unlocked?-100:0,0);
        whole.SetActive(!survival);
        lower.SetActive(survival);
        upper.SetActive(survival);
        lower.transform.localRotation=Quaternion.Euler(0,unlocked?100:0,0);
    }
    // For pictures taken while the clock stands still.
    internal void Settle()=>lower.transform.localRotation=Quaternion.identity;

    public void Swing(Vector3 position,float dt)
    {
        Vector3 d=position-transform.position;
        bool near=Mathf.Abs(d.x)<3.6f && Mathf.Abs(d.z)<2.7f;
        transform.localRotation=Quaternion.RotateTowards(transform.localRotation,
            Quaternion.Euler(0,near?100:0,0),300*dt);
    }
}
