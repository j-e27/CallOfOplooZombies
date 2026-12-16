using UnityEngine;

// A visual swing door. The static jambs define the passable opening.
public sealed class PorchDoor : MonoBehaviour
{
    Transform walker;
    void Start() => walker=FindAnyObjectByType<VillageWalk>().transform;
    void Update() => Swing(walker.position,Time.deltaTime);

    public void Swing(Vector3 position,float dt)
    {
        Vector3 d=position-transform.position;
        bool near=Mathf.Abs(d.x)<3.6f && Mathf.Abs(d.z)<2.7f;
        transform.localRotation=Quaternion.RotateTowards(transform.localRotation,
            Quaternion.Euler(0,near?100:0,0),300*dt);
    }
}
