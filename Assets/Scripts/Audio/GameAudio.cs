using System.Collections;
using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Transizione audio all'avvio (A4): parte dallo snapshot "Intro" (solo musica) e
/// dopo qualche secondo sfuma nello snapshot "Bar" (musica bassa + suoni d'ambiente).
/// Tutte le sorgenti della scena hanno l'Output su un gruppo di BarMixer
/// (SFX, Music, Environment): questo script muove solo gli snapshot.
/// </summary>
public class GameAudio : MonoBehaviour
{
    [SerializeField] private AudioMixerSnapshot introSnapshot;
    [SerializeField] private AudioMixerSnapshot barSnapshot;
    [Tooltip("Secondi di sola musica prima che entri l'ambiente.")]
    [SerializeField] private float introTime = 3f;
    [Tooltip("Durata della sfumatura da Intro a Bar.")]
    [SerializeField] private float transitionTime = 4f;

    private IEnumerator Start()
    {
        if (introSnapshot == null || barSnapshot == null) yield break;
        introSnapshot.TransitionTo(0f);
        yield return new WaitForSeconds(introTime);
        barSnapshot.TransitionTo(transitionTime);
    }
}
