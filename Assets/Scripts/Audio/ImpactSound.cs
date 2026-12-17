using UnityEngine;

/// <summary>
/// Suono d'urto (fisica, A4): quando il corpo rigido sbatte contro qualcosa
/// (spinto dal giocatore, trascinato contro un muro, caduto) suona un colpo
/// con un volume proporzionale alla velocità dell'urto.
/// Serve un Rigidbody non cinematico su questo oggetto o sull'altro.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class ImpactSound : MonoBehaviour
{
    [SerializeField] private AudioClip impactClip;
    [Tooltip("Sotto questa velocità d'urto (unità/s) non si sente niente: evita i colpetti mentre scivola.")]
    [SerializeField] private float minSpeed = 4f;
    [Tooltip("Velocità d'urto (unità/s) a cui il colpo è a pieno volume. La scena è in scala ~9x.")]
    [SerializeField] private float loudSpeed = 30f;
    [Tooltip("Pausa minima tra due colpi, così un rimbalzo non diventa una raffica.")]
    [SerializeField] private float cooldown = 0.2f;

    private AudioSource source;
    private float lastTime = -1f;

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        source.playOnAwake = false;
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (impactClip == null || Time.time - lastTime < cooldown) return;
        float speed = collision.relativeVelocity.magnitude;
        if (speed < minSpeed) return;
        lastTime = Time.time;
        source.PlayOneShot(impactClip, Mathf.Clamp01(speed / loudSpeed));
    }
}
