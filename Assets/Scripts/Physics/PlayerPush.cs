using UnityEngine;

/// <summary>
/// Permette al giocatore (CharacterController) di spingere i corpi rigidi camminandoci contro:
/// sedie, poltrone, tavoli. Il CharacterController da solo non applica forze, quindi
/// la spinta la diamo noi quando lo spostamento tocca un collider con un Rigidbody.
/// La forza è la stessa per tutti: gli oggetti leggeri (sedie) partono subito,
/// quelli pesanti (tavoli) si muovono più lentamente.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerPush : MonoBehaviour
{
    [Tooltip("Forza della spinta (newton). Accelerazione = forza / massa dell'oggetto.")]
    [SerializeField] private float pushForce = 600f;
    [Tooltip("Oltre questa velocità (unità/s) l'oggetto non viene più spinto: non va più veloce del giocatore.")]
    [SerializeField] private float maxPushSpeed = 12f;

    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        Rigidbody body = hit.collider.attachedRigidbody;
        if (body == null || body.isKinematic) return;
        if (hit.moveDirection.y < -0.3f) return;   // ci stiamo camminando sopra, non lo spingiamo

        Vector3 dir = new Vector3(hit.moveDirection.x, 0f, hit.moveDirection.z);
        if (dir.sqrMagnitude < 1e-4f) return;
        dir.Normalize();

        if (Vector3.Dot(body.linearVelocity, dir) >= maxPushSpeed) return;

        // Spinta all'altezza del baricentro: l'oggetto scivola invece di ribaltarsi subito.
        Vector3 point = new Vector3(hit.point.x, body.worldCenterOfMass.y, hit.point.z);
        body.AddForceAtPosition(dir * pushForce * Time.deltaTime, point, ForceMode.Impulse);
    }
}
