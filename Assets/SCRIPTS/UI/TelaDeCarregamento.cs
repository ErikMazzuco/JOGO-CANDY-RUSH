using UnityEngine;
using UnityEngine.SceneManagement;

// Tela "Carregando..." que aparece quando o jogo abre.
// Fica numa cena levinha (Carregando) que é a PRIMEIRA do Build Settings:
// ela mostra a lula pulando e uma barra, enquanto carrega a próxima cena
// (o jogo) por trás, com LoadSceneAsync.
// Pra criar a cena: menu Candy Rush > 6 - Criar tela de carregamento.
public class TelaDeCarregamento : MonoBehaviour
{
    public string titulo = "Candy Rush";
    [Tooltip("Tempo mínimo na tela (segundos), pra não piscar rápido demais em PC bom.")]
    public float tempoMinimo = 2f;

    public string[] dicas =
    {
        "Dica: aperte S para rolar por baixo dos doces!",
        "Dica: pegue TODOS os sushis para ganhar.",
        "Dica: cada sushi deixa você mais rápido.",
        "Dica: ESC pausa o jogo a qualquer momento.",
        "Dica: no ar, aperte S para cair rapidinho."
    };

    AsyncOperation carregamento;
    float inicio;
    float progressoNaTela;      // o que a barra mostra (anda suave)
    bool saindo;
    float horaDeSair;
    string dica;

    Texture2D fundo, icone;

    void Start()
    {
        Time.timeScale = 1f;
        inicio = Time.unscaledTime;
        fundo = DoceUI.Gradiente(new Color(1f, 0.55f, 0.78f), new Color(0.45f, 0.18f, 0.08f));
        icone = DoceUI.Imagem("icone");
        if (dicas != null && dicas.Length > 0) dica = dicas[Random.Range(0, dicas.Length)];

        int proxima = SceneManager.GetActiveScene().buildIndex + 1;
        if (proxima <= 0 || proxima >= SceneManager.sceneCountInBuildSettings)
        {
            Debug.LogWarning("TelaDeCarregamento: não tem próxima cena no Build Settings.");
            return;
        }

        carregamento = SceneManager.LoadSceneAsync(proxima);
        carregamento.allowSceneActivation = false;   // espera a gente mandar trocar
    }

    void Update()
    {
        if (carregamento == null) return;

        // a Unity vai de 0 a 0.9 carregando; 0.9 = pronto, esperando pra trocar
        float real = Mathf.Clamp01(carregamento.progress / 0.9f);
        float peloTempo = Mathf.Clamp01((Time.unscaledTime - inicio) / tempoMinimo);
        float alvo = Mathf.Min(real, peloTempo);
        progressoNaTela = Mathf.MoveTowards(progressoNaTela, alvo, Time.unscaledDeltaTime * 1.5f);

        if (!saindo && progressoNaTela >= 1f)
        {
            saindo = true;
            horaDeSair = Time.unscaledTime;
        }

        // um tempinho com a barra cheia e... troca de cena!
        if (saindo && Time.unscaledTime - horaDeSair > 0.35f)
            carregamento.allowSceneActivation = true;
    }

    void OnGUI()
    {
        float W = Screen.width, H = Screen.height;
        float t = Time.unscaledTime;

        GUI.DrawTexture(new Rect(0, 0, W, H), fundo);

        // lula pulando (e esticando quando sobe)
        float pulo = Mathf.Abs(Mathf.Sin(t * 3.2f));
        float tam = H * 0.3f;
        float estica = 1f + 0.06f * pulo;
        Rect rIcone = new Rect(W / 2f - tam / 2f / estica, H * 0.36f - tam - pulo * H * 0.05f, tam / estica, tam * estica);
        if (icone != null)
        {
            Matrix4x4 antes = GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Sin(t * 1.6f) * 6f, rIcone.center);
            GUI.DrawTexture(rIcone, icone, ScaleMode.StretchToFill, true);
            GUI.matrix = antes;
        }

        // sombrinha no "chão", que encolhe quando a lula sobe
        float sombraW = tam * (0.7f - 0.25f * pulo);
        DoceUI.Arredondado(new Rect(W / 2f - sombraW / 2f, H * 0.37f, sombraW, H * 0.025f),
                           new Color(0.3f, 0.05f, 0.15f, 0.35f), H * 0.0125f);

        // título
        DoceUI.Texto(new Rect(0, H * 0.42f, W, H * 0.14f), titulo,
                     Mathf.RoundToInt(H * 0.11f), Color.white, DoceUI.Chocolate, H * 0.007f);

        // barra de progresso (mesmo estilo da barra da corrida)
        float bw = Mathf.Min(W * 0.7f, H * 0.8f), bh = H * 0.035f, borda = H * 0.006f;
        Rect barra = new Rect(W / 2f - bw / 2f, H * 0.62f, bw, bh);
        DoceUI.Arredondado(new Rect(barra.x - borda, barra.y - borda, barra.width + borda * 2f, barra.height + borda * 2f),
                           DoceUI.Chocolate, (bh + borda * 2f) / 2f);
        DoceUI.Arredondado(barra, new Color(1f, 0.85f, 0.92f, 0.35f), bh / 2f);
        if (progressoNaTela > 0.01f)
            DoceUI.Arredondado(new Rect(barra.x, barra.y, Mathf.Max(bh, barra.width * progressoNaTela), bh),
                               new Color(1f, 0.42f, 0.72f), bh / 2f);

        // "Carregando..." com os pontinhos andando + porcentagem
        int pontos = 1 + Mathf.FloorToInt(t * 3f) % 3;
        string texto = saindo ? "Pronto!" : "Carregando" + new string('.', pontos);
        DoceUI.Texto(new Rect(barra.x, barra.yMax + H * 0.02f, bw, H * 0.06f), texto,
                     Mathf.RoundToInt(H * 0.04f), DoceUI.Creme, DoceUI.Chocolate, H * 0.0035f, TextAnchor.MiddleLeft);
        DoceUI.Texto(new Rect(barra.x, barra.yMax + H * 0.02f, bw, H * 0.06f), Mathf.RoundToInt(progressoNaTela * 100f) + "%",
                     Mathf.RoundToInt(H * 0.04f), Color.white, DoceUI.Chocolate, H * 0.0035f, TextAnchor.MiddleRight);

        // dica embaixo
        if (!string.IsNullOrEmpty(dica))
            DoceUI.Texto(new Rect(0, H * 0.86f, W, H * 0.06f), dica,
                         Mathf.RoundToInt(H * 0.032f), Color.white, DoceUI.Chocolate, H * 0.003f);
    }
}
