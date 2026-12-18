using UnityEngine;

public sealed class FishMotion : MonoBehaviour
{
    public Transform chest, flank, waist, stalk, tail, dorsal, leftFin, rightFin;

    // Each rotation is relative to the preceding joint. Keep the head steady as the wave travels aft.
    public void FollowGlaze(float free,bool left)
    {
        if(free>=1) return;
        void Blend(Transform joint,float x,float y) =>
            joint.localRotation=Quaternion.Slerp(Quaternion.Euler(x,left?-y:y,0),joint.localRotation,free);
        Blend(chest,0,23); Blend(flank,0,-9); Blend(waist,0,-17);
        Blend(stalk,0,-11); Blend(tail,0,-5); Blend(dorsal,0,0);
        Blend(leftFin,-43,0); Blend(rightFin,43,0);
    }

    public void Swim(float seconds, float vigor)
    {
        float t = seconds * 7.4f;
        float rate = Mathf.Clamp01(vigor);
        float beat = .18f + .82f * rate;
        chest.localRotation = Quaternion.Euler(0f, -3f * beat * Mathf.Sin(t), 0f);
        flank.localRotation = Quaternion.Euler(0f, 5f * beat * Mathf.Sin(t - .42f), 0f);
        waist.localRotation = Quaternion.Euler(0f, 8f * beat * Mathf.Sin(t - 1.16f), 0f);
        stalk.localRotation = Quaternion.Euler(0f, 10f * beat * Mathf.Sin(t - 1.93f), 0f);
        tail.localRotation = Quaternion.Euler(6f * beat * Mathf.Cos(t - 2.1f),
            21f * beat * Mathf.Sin(t - 2.86f), 3f * Mathf.Sin(t * .52f));
        dorsal.localRotation = Quaternion.Euler(7f * beat * Mathf.Sin(t - .95f), 0f, 0f);
        float fan = 7f - 12f * rate + 10f * Mathf.Cos(t * .74f);
        float lift = 7f * Mathf.Sin(t * .74f);
        leftFin.localRotation = Quaternion.Euler(lift, -fan, 0f);
        rightFin.localRotation = Quaternion.Euler(-lift, fan, 0f);
    }
}