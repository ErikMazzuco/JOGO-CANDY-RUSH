using UnityEngine;

// Vai na câmera (o ControleDoJogo coloca sozinho).
// 1) Faz a câmera tremer quando pede (Efeitos.Tremer).
// 2) Como a câmera é filha do jogador, quando ele "achata" para rolar a câmera
//    desceria junto. Aqui a gente compensa, pra câmera ficar no mesmo lugar.
public class CameraDoJogo : MonoBehaviour
{
    public static CameraDoJogo Atual { get; private set; }

    Vector3 posicaoBase;
    Vector3 escalaDoPaiNoComeco = Vector3.one;

    float forca;
    float duracao = 1f;
    float inicio = -10f;
    float semente;

    void Awake()
    {
        Atual = this;
        posicaoBase = transform.localPosition;
        if (transform.parent != null) escalaDoPaiNoComeco = transform.parent.localScale;
        semente = Random.Range(0f, 100f);
    }

    void OnDestroy()
    {
        if (Atual == this) Atual = null;
    }

    public void Tremer(float novaForca, float novaDuracao)
    {
        // se já está tremendo mais forte, não diminui
        if (ForcaAgora() > novaForca) return;
        forca = novaForca;
        duracao = Mathf.Max(0.01f, novaDuracao);
        inicio = Time.unscaledTime;
    }

    float ForcaAgora()
    {
        float t = (Time.unscaledTime - inicio) / duracao;
        if (t >= 1f) return 0f;
        return forca * (1f - t) * (1f - t);   // começa forte e vai acalmando
    }

    void LateUpdate()
    {
        Vector3 p = posicaoBase;

        // compensa o "achatado" do jogador
        Transform pai = transform.parent;
        if (pai != null)
        {
            Vector3 e = pai.localScale;
            if (e.x != 0f) p.x *= escalaDoPaiNoComeco.x / e.x;
            if (e.y != 0f) p.y *= escalaDoPaiNoComeco.y / e.y;
            if (e.z != 0f) p.z *= escalaDoPaiNoComeco.z / e.z;
        }
        transform.localPosition = p;

        // tremidinha (para na pausa)
        float f = ForcaAgora();
        if (f > 0f && Time.timeScale > 0f)
        {
            float t = Time.unscaledTime * 35f;
            Vector3 balanco = new Vector3(
                Mathf.PerlinNoise(semente, t) - 0.5f,
                Mathf.PerlinNoise(semente + 10f, t) - 0.5f,
                0f) * 2f * f;
            transform.position += transform.rotation * balanco;
        }
    }
}
