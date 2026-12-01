
using UnityEngine;

public class PlayerSons : MonoBehaviour
{
    public AudioSource audioSource;

    public AudioClip somPulo;
    public AudioClip somLateral;

    // se faltar o AudioSource ou o som, simplesmente não toca (em vez de dar erro)
    public void TocarPulo()
    {
        if (audioSource != null && somPulo != null) audioSource.PlayOneShot(somPulo);
    }

    public void TocarLateral()
    {
        if (audioSource != null && somLateral != null) audioSource.PlayOneShot(somLateral);
    }
}
