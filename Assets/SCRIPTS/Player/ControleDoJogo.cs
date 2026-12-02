using UnityEngine;
using UnityEngine.SceneManagement;

// O "cérebro" da partida:
//  - contagem "3, 2, 1, VAI!" antes de correr
//  - pausa com ESC (ou P): continuar, reiniciar, opções e menu
//  - cronômetro e barra de progresso até a chegada
//  - reiniciar a fase / voltar pro menu (usado pelas outras telas)
//
// Ele se cria sozinho toda vez que a cena carrega: NÃO precisa colocar na cena.
public class ControleDoJogo : MonoBehaviour
{
    public enum Estado { Menu, Contagem, Correndo, Pausado, Fim }

    static ControleDoJogo atual;

    // Perguntas que os outros scripts fazem
    public static Estado EstadoAtual { get { return atual != null ? atual.estado : Estado.Correndo; } }
    public static bool PodeJogar { get { return atual == null || atual.estado == Estado.Correndo; } }
    public static bool MostrarHUD { get { return atual == null || atual.estado != Estado.Menu; } }
    public static float Tempo { get { return atual != null ? atual.tempo : 0f; } }

    const float duracaoDeCadaNumero = 0.7f;   // quanto tempo cada número da contagem fica na tela

    Estado estado = Estado.Menu;
    float tempo;                 // cronômetro da corrida (para na pausa)
    float inicioDaContagem;
    float horaDoVai = -10f;
    float horaDaPausa;
    bool opcoesAbertas;

    Transform jogador;
    float zInicial;

    Texture2D escurecer, painel, botaoLargo;

    // ---------- instalação automática ----------

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Instalar()
    {
        Opcoes.AplicarVolume();
        SceneManager.sceneLoaded -= AoCarregarCena;   // evita registrar duas vezes
        SceneManager.sceneLoaded += AoCarregarCena;
    }

    static void AoCarregarCena(Scene cena, LoadSceneMode modo)
    {
        if (modo != LoadSceneMode.Single) return;
        if (Object.FindFirstObjectByType<TelaDeCarregamento>() != null) return;   // na tela de carregamento não precisa
        new GameObject("ControleDoJogo").AddComponent<ControleDoJogo>();
    }

    void Awake()
    {
        atual = this;
        escurecer = DoceUI.Cor(new Color(0.2f, 0.05f, 0.1f, 0.55f));
        painel = DoceUI.Imagem("painel_laranja");
        botaoLargo = DoceUI.Imagem("botao_largo_rosa");

        Opcoes.AplicarModoNoite();
    }

    void Start()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p != null)
        {
            jogador = p.transform;
            zInicial = jogador.position.z;
        }

        // a lula com a cor do personagem escolhido
        Personagens.AplicarNoJogador();

        // a câmera que treme e acompanha o "rolar"
        Camera cam = Camera.main;
        if (cam != null && cam.GetComponent<CameraDoJogo>() == null)
            cam.gameObject.AddComponent<CameraDoJogo>();

        // voltou de um "jogar de novo" (ou não tem tela inicial)? já começa a contagem
        bool temMenu = Object.FindFirstObjectByType<TelaInicial>() != null;
        if (TelaInicial.jogoComecou || !temMenu) IniciarContagem();
        else estado = Estado.Menu;
    }

    void OnDestroy()
    {
        if (atual == this) atual = null;
    }

    // ---------- comandos usados pelos outros scripts ----------

    public static void IniciarContagem()
    {
        if (atual == null) { Time.timeScale = 1f; return; }
        atual.estado = Estado.Contagem;
        atual.inicioDaContagem = Time.unscaledTime;
        atual.tempo = 0f;
        Time.timeScale = 0f;   // tudo parado enquanto conta
    }

    public static void FimDeJogo()
    {
        if (atual != null) atual.estado = Estado.Fim;   // o cronômetro para aqui
    }

    public static void Reiniciar(bool voltarProMenu)
    {
        TelaInicial.jogoComecou = !voltarProMenu;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        Opcoes.Salvar();

        Scene cena = SceneManager.GetActiveScene();
        if (cena.buildIndex >= 0)
        {
            SceneManager.LoadScene(cena.buildIndex);
        }
        else
        {
#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                cena.path, new LoadSceneParameters(LoadSceneMode.Single));
#endif
        }
    }

    void Pausar()
    {
        estado = Estado.Pausado;
        horaDaPausa = Time.unscaledTime;
        opcoesAbertas = false;
        Time.timeScale = 0f;
        AudioListener.pause = true;
    }

    void Continuar()
    {
        estado = Estado.Correndo;
        opcoesAbertas = false;
        Opcoes.Salvar();
        Time.timeScale = 1f;
        AudioListener.pause = false;
    }

    // ---------- a cada frame ----------

    void Update()
    {
        bool apertouPausa = Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P);

        switch (estado)
        {
            case Estado.Contagem:
                if (Time.unscaledTime - inicioDaContagem >= duracaoDeCadaNumero * 3f)
                {
                    estado = Estado.Correndo;
                    horaDoVai = Time.unscaledTime;
                    Time.timeScale = 1f;
                }
                break;

            case Estado.Correndo:
                tempo += Time.deltaTime;
                if (apertouPausa) Pausar();
                break;

            case Estado.Pausado:
                if (apertouPausa)
                {
                    if (opcoesAbertas) { opcoesAbertas = false; Opcoes.Salvar(); }
                    else Continuar();
                }
                break;
        }
    }

    // se a janela do jogo perder o foco (alt+tab), pausa sozinho
    void OnApplicationFocus(bool temFoco)
    {
        if (!temFoco && estado == Estado.Correndo) Pausar();
    }

    // ---------- desenho na tela ----------

    void OnGUI()
    {
        if (estado == Estado.Menu) return;
        GUI.depth = -20;   // por cima do placar

        float W = Screen.width, H = Screen.height;

        if (estado != Estado.Fim) DesenharHUD(W, H);

        if (estado == Estado.Contagem) DesenharContagem(W, H);
        else if (Time.unscaledTime - horaDoVai < 0.8f) DesenharVai(W, H);

        if (estado == Estado.Pausado) DesenharPausa(W, H);
    }

    void DesenharHUD(float W, float H)
    {
        // cronômetro no canto de cima, à direita
        DoceUI.Texto(new Rect(W - H * 0.45f - H * 0.03f, H * 0.025f, H * 0.45f, H * 0.04f), "TEMPO",
                     Mathf.RoundToInt(H * 0.025f), DoceUI.Creme, DoceUI.Chocolate, H * 0.0025f, TextAnchor.MiddleRight);
        DoceUI.Texto(new Rect(W - H * 0.45f - H * 0.03f, H * 0.06f, H * 0.45f, H * 0.06f), Recordes.Formatar(tempo),
                     Mathf.RoundToInt(H * 0.05f), Color.white, DoceUI.Chocolate, H * 0.004f, TextAnchor.MiddleRight);

        // barra de progresso até a chegada, embaixo do placar de sushis
        float zChegada = GerenciadorDeSushis.ZDaChegada;
        if (jogador == null || zChegada <= zInicial) return;
        float progresso = Mathf.Clamp01((jogador.position.z - zInicial) / (zChegada - zInicial));

        float bw = H * 0.55f, bh = H * 0.022f;
        Rect barra = new Rect(W / 2f - bw / 2f, H * 0.14f, bw, bh);
        float borda = H * 0.005f;

        DoceUI.Arredondado(new Rect(barra.x - borda, barra.y - borda, barra.width + borda * 2f, barra.height + borda * 2f),
                           DoceUI.Chocolate, (bh + borda * 2f) / 2f);
        DoceUI.Arredondado(barra, new Color(1f, 0.85f, 0.92f, 0.35f), bh / 2f);
        if (progresso > 0.01f)
            DoceUI.Arredondado(new Rect(barra.x, barra.y, Mathf.Max(bh, barra.width * progresso), bh),
                               new Color(1f, 0.42f, 0.72f), bh / 2f);

        // bandeirinha xadrez na chegada
        float q = bh * 0.6f;
        float fx = barra.xMax + borda * 2f, fy = barra.center.y - q;
        for (int i = 0; i < 2; i++)
            for (int j = 0; j < 2; j++)
                DoceUI.Arredondado(new Rect(fx + i * q, fy + j * q, q, q), (i + j) % 2 == 0 ? Color.white : DoceUI.Chocolate, 0f);

        // bolinha mostrando onde o jogador está
        float r = bh * 1.5f;
        float cx = barra.x + barra.width * progresso;
        DoceUI.Arredondado(new Rect(cx - r / 2f - borda, barra.center.y - r / 2f - borda, r + borda * 2f, r + borda * 2f),
                           DoceUI.Chocolate, r / 2f + borda);
        DoceUI.Arredondado(new Rect(cx - r / 2f, barra.center.y - r / 2f, r, r), DoceUI.Creme, r / 2f);
    }

    void DesenharContagem(float W, float H)
    {
        float passou = Time.unscaledTime - inicioDaContagem;
        int indice = Mathf.Clamp(Mathf.FloorToInt(passou / duracaoDeCadaNumero), 0, 2);
        float t = (passou - indice * duracaoDeCadaNumero) / duracaoDeCadaNumero;   // 0..1 dentro de cada número

        string[] numeros = { "3", "2", "1" };
        Color[] cores = { new Color(1f, 0.55f, 0.8f), DoceUI.Creme, new Color(0.6f, 0.85f, 1f) };

        float pop = 1f + 0.6f * Mathf.Pow(1f - Mathf.Clamp01(t * 4f), 2f);   // nasce grande e encolhe
        float alfa = t > 0.8f ? Mathf.Clamp01((1f - t) / 0.2f) : 1f;          // some no final
        Color cor = cores[indice];
        cor.a = alfa;

        DoceUI.Texto(new Rect(0, H * 0.3f, W, H * 0.3f), numeros[indice],
                     Mathf.RoundToInt(H * 0.22f * pop), cor, DoceUI.Chocolate, H * 0.01f);
    }

    void DesenharVai(float W, float H)
    {
        float t = (Time.unscaledTime - horaDoVai) / 0.8f;
        float escala = 1f + 0.5f * t;
        Color cor = new Color(0.65f, 1f, 0.55f, 1f - t);
        DoceUI.Texto(new Rect(0, H * 0.3f, W, H * 0.3f), "VAI!",
                     Mathf.RoundToInt(H * 0.2f * escala), cor, DoceUI.Chocolate, H * 0.01f);
    }

    void DesenharPausa(float W, float H)
    {
        GUI.DrawTexture(new Rect(0, 0, W, H), escurecer);

        if (opcoesAbertas)
        {
            if (Opcoes.DesenharPainel(W, H)) opcoesAbertas = false;
            return;
        }

        float entrada = Mathf.Clamp01((Time.unscaledTime - horaDaPausa) / 0.2f);
        float escala = 0.85f + 0.15f * Mathf.Sin(entrada * Mathf.PI * 0.5f);

        float pw = Mathf.Min(W * 0.9f, H * 0.7f) * escala;
        float ph = H * 0.84f * escala;
        Rect r = new Rect(W / 2f - pw / 2f, H / 2f - ph / 2f, pw, ph);
        DoceUI.Painel(r, painel);

        DoceUI.Texto(new Rect(r.x, r.y + ph * 0.05f, pw, ph * 0.14f), "PAUSADO",
                     Mathf.RoundToInt(H * 0.075f * escala), Color.white, DoceUI.Chocolate, H * 0.006f);

        float bh = H * 0.11f * escala;
        float bw = bh * 306f / 148f;
        float y = r.y + ph * 0.24f;
        int tam = Mathf.RoundToInt(H * 0.036f * escala);

        if (DoceUI.Botao(new Rect(W / 2f - bw / 2f, y, bw, bh), botaoLargo, "CONTINUAR", tam)) Continuar();
        y += bh * 1.12f;
        if (DoceUI.Botao(new Rect(W / 2f - bw / 2f, y, bw, bh), botaoLargo, "REINICIAR", tam)) Reiniciar(false);
        y += bh * 1.12f;
        if (DoceUI.Botao(new Rect(W / 2f - bw / 2f, y, bw, bh), botaoLargo, "OPÇÕES", tam)) opcoesAbertas = true;
        y += bh * 1.12f;
        if (DoceUI.Botao(new Rect(W / 2f - bw / 2f, y, bw, bh), botaoLargo, "MENU", tam)) Reiniciar(true);

        DoceUI.Texto(new Rect(r.x, r.yMax - ph * 0.09f, pw, ph * 0.06f), "ESC para continuar",
                     Mathf.RoundToInt(H * 0.026f), DoceUI.Creme, DoceUI.Chocolate, H * 0.0025f);
    }
}
