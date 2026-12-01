
using UnityEngine;

// Sushi coletável (versão do Erik).
// Antes ele dependia só do trigger (OnTriggerEnter), que às vezes não dispara
// quando o Toddynho passa rápido. Agora ele também confere a distância até o
// jogador a cada frame (igual ao SushiColetavel), então sempre é pego.
public class Coletavel : MonoBehaviour
{
    public int valor = 10;
    public float raioParaPegar = 2f;     // quão perto o Toddynho precisa passar
    public float alturaParaPegar = 5f;   // diferença de altura máxima

    Transform jogador;
    bool pego;

    void Start()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p != null) jogador = p.transform;
    }

    void Update()
    {
        if (pego || jogador == null) return;

        Vector3 diferenca = jogador.position - transform.position;
        float alturaDiferente = Mathf.Abs(diferenca.y);
        diferenca.y = 0f; // olha só a distância "no chão"

        if (diferenca.magnitude < raioParaPegar && alturaDiferente < alturaParaPegar)
            Pegar();
    }

    // continua funcionando pelo trigger também, se ele disparar
    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player") || other.GetComponentInParent<RunnerController>() != null)
            Pegar();
    }

    void Pegar()
    {
        if (pego) return;
        pego = true;

        // soma os pontos se existir o texto de PONTOS na cena (não é obrigatório)
        Pontuacao pontuacao = Object.FindFirstObjectByType<Pontuacao>();
        if (pontuacao != null) pontuacao.AdicionarPontos(valor);

        // estourinho de brilho + tremidinha bem leve
        Efeitos.Explosao(transform.position, new Color(1f, 0.6f, 0.45f), Color.white, 14, 4f, 0.25f);
        Efeitos.Tremer(0.04f, 0.12f);

        // some sempre; o GerenciadorDeSushis percebe que sumiu e conta no placar
        Destroy(gameObject);
    }
}
