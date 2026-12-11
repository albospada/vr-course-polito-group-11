using System.Collections;
using UnityEngine;

/// <summary>
/// REACT (2): lo sgabello/la sedia gira su se stesso attorno all'asse verticale
/// con un piccolo saltello, rallentando alla fine (come uno sgabello girevole).
/// </summary>
public class StoolSpin : Interactable
{
    [SerializeField] private float spinDegrees = 360f;
    [SerializeField] private float spinTime = 1.0f;
    [SerializeField] private float hopHeight = 0.03f;
    [SerializeField] private AudioSource squeak;

    private bool busy;
    public override bool CanInteract => !busy;

    public override void Interact()
    {
        if (!busy) StartCoroutine(SpinRoutine());
    }

    private IEnumerator SpinRoutine()
    {
        busy = true;
        if (squeak) squeak.Play();

        Vector3 startPos = transform.position;
        Quaternion startRot = transform.rotation;
        Bounds b = GetWorldBounds();
        Vector3 pivot = new Vector3(b.center.x, startPos.y, b.center.z);

        for (float t = 0f; t < spinTime; t += Time.deltaTime)
        {
            float k = t / spinTime;
            float eased = 1f - Mathf.Pow(1f - k, 3f);          // ease-out
            Quaternion spin = Quaternion.AngleAxis(spinDegrees * eased, Vector3.up);
            Vector3 hop = Vector3.up * (Mathf.Sin(k * Mathf.PI) * hopHeight);
            transform.SetPositionAndRotation(pivot + spin * (startPos - pivot) + hop, spin * startRot);
            yield return null;
        }

        Quaternion end = Quaternion.AngleAxis(spinDegrees, Vector3.up);
        transform.SetPositionAndRotation(pivot + end * (startPos - pivot), end * startRot);
        busy = false;
    }
}
