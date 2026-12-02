using System.Collections.Generic;
using UnityEngine;

// Conta os sushis, mostra o placar e, na linha de chegada,
// diz se ganhou (pegou todos) ou perdeu (faltou algum).
// Também salva os recordes (mais sushis e melhor tempo).
public class GerenciadorDeSushis : MonoBehaviour
{
    public float zDaChegada = 600f;          // onde fica a linha de chegada
    public AudioClip somDePegar;              // som quando pega um sushi
    [Range(0f, 1f)] public float volumeDoSom = 0.3f;   // 0 = mudo, 1 = volume máximo
    public bool esconderPlacar = false;       // marque pra esconder o "SUSHIS 0 / 18" do topo da tela

    [Header("Fica mais rápido a cada sushi")]
    public float aumentoPorSushi = 0.6f;      // quanto a velocidade aumenta a cada sushi
    public float velocidadeMaxima = 16f;      // limite, pra não ficar impossível

    [Header("Textos")]
    public string textoGanhou = "VOCÊ GANHOU!";
    public string textoPerdeu = "QUASE!";

    static GerenciadorDeSushis atual;

    // outros scripts (barra de progresso, tela de batida) leem daqui
    public static float ZDaChegada { get { return atual != null ? atual.zDaChegada : 0f; } }
    public static int Pegos { get { return atual != null ? atual.pegos : 0; } }
    public static int Total { get { return atual != null ? atual.total : 0; } }

    int total;
    int pegos;
    float horaUltimoSushi = -10f;
    bool acabou;
    bool ganhou;
    float horaDoFim;
    float tempoFinal;
    bool recordeDeSushis, recordeDeTempo;

    Transform jogador;
    List<Coletavel> sushisDoErik;   // os sushis do Erik (script Coletavel) também contam
    RunnerController corredor;
    Camera cameraDoJogo;
    float campoDeVisaoInicial;
    float velocidadeInicial;
    AudioSource caixaDeSom;
    Texture2D escurecer, painel, botaoDeNovo, botaoMenu;

    void Awake()
    {
        atual = this;
        escurecer = DoceUI.Cor(new Color(0.2f, 0.05f, 0.1f, 0.5f));
        painel = DoceUI.Imagem("painel_laranja");
        botaoDeNovo = DoceUI.Imagem("botao_jogar_de_novo");
        botaoMenu = DoceUI.Imagem("botao_menu");
    }

    void Start()
    {
        // os sushis do Erik: entram no total, e quando somem (foram pegos) contam como pegos
        sushisDoErik = new List<Coletavel>(Object.FindObjectsByType<Coletavel>(FindObjectsSortMode.None));
        total += sushisDoErik.Count;

        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p != null)
        {
            jogador = p.transform;
            corredor = p.GetComponent<RunnerController>();
            if (corredor != null) velocidadeInicial = corredor.forwardSpeed;
        }
        cameraDoJogo = Camera.main;
        if (cameraDoJogo != null) campoDeVisaoInicial = cameraDoJogo.fieldOfView;
        caixaDeSom = gameObject.AddComponent<AudioSource>();
        caixaDeSom.playOnAwake = false;
    }

    // cada sushi chama isto quando o jogo começa ("estou aqui!"), assim a conta do total fica certa
    public static void Registrar()
    {
        if (atual != null) atual.total++;
    }

    // os sushis chamam isto quando são pegos
    public static void Pegou()
    {
        if (atual == null || atual.acabou) return;
        atual.pegos++;
        atual.horaUltimoSushi = Time.unscaledTime;
        if (atual.somDePegar != null) atual.caixaDeSom.PlayOneShot(atual.somDePegar, atual.volumeDoSom);

        // cada sushi deixa o Toddynho um pouquinho mais rápido
        if (atual.corredor != null)
            atual.corredor.forwardSpeed = Mathf.Min(atual.corredor.forwardSpeed + atual.aumentoPorSushi, atual.velocidadeMaxima);
    }

    void Update()
    {
        // a câmera "abre" um pouco quando está mais rápido (dá sensação de velocidade)
        if (cameraDoJogo != null && corredor != null && velocidadeInicial > 0f)
        {
            float extra = (corredor.forwardSpeed - velocidadeInicial) * 1.2f;
            cameraDoJogo.fieldOfView = Mathf.Lerp(cameraDoJogo.fieldOfView, campoDeVisaoInicial + extra, Time.deltaTime * 3f);
        }

        // um sushi do Erik sumiu? então o Toddynho pegou ele
        if (sushisDoErik != null)
        {
            for (int i = sushisDoErik.Count - 1; i >= 0; i--)
            {
                if (sushisDoErik[i] == null)
                {
                    sushisDoErik.RemoveAt(i);
                    Pegou();
                }
            }
        }

        if (acabou || jogador == null) return;
        if (ControleDoJogo.EstadoAtual == ControleDoJogo.Estado.Fim) return;   // já bateu
        if (jogador.position.z >= zDaChegada) Terminar();
    }

    void Terminar()
    {
        acabou = true;
        ganhou = pegos >= total;
        horaDoFim = Time.unscaledTime;

        // para o cronômetro e guarda os recordes
        tempoFinal = ControleDoJogo.Tempo;
        ControleDoJogo.FimDeJogo();
        recordeDeSushis = Recordes.RegistrarSushis(pegos);
        if (ganhou) recordeDeTempo = Recordes.RegistrarTempo(tempoFinal);

        // confete de comemoração
        if (ganhou)
        {
            Vector3 frente = jogador.position + Vector3.up * 2f + Vector3.forward * 3f;
            Efeitos.Explosao(frente, new Color(1f, 0.45f, 0.75f), new Color(1f, 0.95f, 0.6f), 60, 10f, 0.5f);
            Efeitos.Explosao(frente, new Color(0.55f, 0.85f, 1f), Color.white, 40, 8f, 0.4f);
        }

        // para o Toddynho
        foreach (MonoBehaviour m in jogador.GetComponents<MonoBehaviour>()) m.enabled = false;
        Rigidbody corpo = jogador.GetComponent<Rigidbody>();
        if (corpo != null) corpo.isKinematic = true;
    }

    void OnGUI()
    {
        float W = Screen.width, H = Screen.height;

        // placar fixo no topo da tela (some só enquanto a tela inicial está aberta)
        if (!esconderPlacar && !acabou && ControleDoJogo.MostrarHUD)
        {
            float pulo = Mathf.Clamp01(1f - (Time.unscaledTime - horaUltimoSushi) * 4f); // "pulinho" quando pega
            float placaW = H * 0.42f, placaH = H * 0.11f;
            Rect fundo = DoceUI.Escalar(new Rect(W / 2f - placaW / 2f, H * 0.02f, placaW, placaH), 1f + 0.12f * pulo);
            DoceUI.Texto(new Rect(fundo.x, fundo.y - fundo.height * 0.04f, fundo.width, fundo.height),
                         Personagens.Atual.coletavelPlural + "  " + pegos + " / " + total,
                         Mathf.RoundToInt(H * 0.045f * (1f + 0.15f * pulo)), Color.white, DoceUI.Chocolate, H * 0.004f);
        }

        if (!acabou) return;
        GUI.depth = -10;

        Event e = Event.current;
        if (e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter))
        {
            e.Use();
            ControleDoJogo.Reiniciar(false);
            return;
        }

        GUI.DrawTexture(new Rect(0, 0, W, H), escurecer);

        float entrada = Mathf.Clamp01((Time.unscaledTime - horaDoFim) / 0.25f);
        float escala = 0.85f + 0.15f * Mathf.Sin(entrada * Mathf.PI * 0.5f);

        float pw = Mathf.Min(W * 0.9f, H * 0.95f) * escala;
        float ph = H * 0.72f * escala;
        Rect r = new Rect(W / 2f - pw / 2f, H / 2f - ph / 2f, pw, ph);
        DoceUI.Painel(r, painel);

        string titulo = ganhou ? textoGanhou : textoPerdeu;
        string detalhe = ganhou
            ? "Você pegou todos os " + total + " " + Personagens.Atual.coletavelPlural.ToLower() + "!"
            : (total - pegos == 1 ? "Faltou 1..." : "Faltaram " + (total - pegos) + " " + Personagens.Atual.coletavelPlural.ToLower() + "...");

        DoceUI.Texto(new Rect(r.x, r.y + ph * 0.06f, pw, ph * 0.18f), titulo,
                     Mathf.RoundToInt(H * 0.085f * escala), Color.white, DoceUI.Chocolate, H * 0.006f);
        DoceUI.Texto(new Rect(r.x, r.y + ph * 0.25f, pw, ph * 0.1f), detalhe,
                     Mathf.RoundToInt(H * 0.04f * escala), DoceUI.Creme, DoceUI.Chocolate, H * 0.0035f);

        // tempo e recordes
        string linhaTempo = "TEMPO  " + Recordes.Formatar(tempoFinal);
        string linhaRecorde = Recordes.TemTempo
            ? "Recorde: " + Recordes.Formatar(Recordes.MelhorTempo) + "   |   mais doces: " + Recordes.MelhorSushis
            : "Recorde de doces: " + Recordes.MelhorSushis + "  (pegue todos pra marcar tempo!)";
        DoceUI.Texto(new Rect(r.x, r.y + ph * 0.36f, pw, ph * 0.08f), linhaTempo,
                     Mathf.RoundToInt(H * 0.038f * escala), Color.white, DoceUI.Chocolate, H * 0.0035f);
        DoceUI.Texto(new Rect(r.x, r.y + ph * 0.44f, pw, ph * 0.06f), linhaRecorde,
                     Mathf.RoundToInt(H * 0.026f * escala), DoceUI.Creme, DoceUI.Chocolate, H * 0.0025f);

        if (recordeDeTempo || recordeDeSushis)
            DesenharSeloDeRecorde(r, H, escala);

        float b = H * 0.13f * escala;
        float y = r.y + ph * 0.56f;
        if (DoceUI.Botao(new Rect(W / 2f - b - H * 0.03f, y, b, b), botaoDeNovo)) ControleDoJogo.Reiniciar(false);
        if (DoceUI.Botao(new Rect(W / 2f + H * 0.03f, y, b, b), botaoMenu)) ControleDoJogo.Reiniciar(true);

        int tl = Mathf.RoundToInt(H * 0.03f * escala);
        DoceUI.Texto(new Rect(W / 2f - b - H * 0.03f - b * 0.5f, y + b, b * 2f, H * 0.05f),
                     ganhou ? "jogar de novo" : "tentar novamente", tl, DoceUI.Creme, DoceUI.Chocolate, H * 0.0025f);
        DoceUI.Texto(new Rect(W / 2f + H * 0.03f - b * 0.5f, y + b, b * 2f, H * 0.05f), "menu",
                     tl, DoceUI.Creme, DoceUI.Chocolate, H * 0.0025f);
    }

    // selo "NOVO RECORDE!" inclinado e pulsando no canto do painel
    public static void DesenharSeloDeRecorde(Rect painel, float H, float escala)
    {
        float t = Time.unscaledTime;
        float pulso = 1f + 0.08f * Mathf.Sin(t * 6f);
        Vector2 centro = new Vector2(painel.xMax - painel.width * 0.12f, painel.y + painel.height * 0.06f);

        Matrix4x4 antes = GUI.matrix;
        GUIUtility.RotateAroundPivot(12f, centro);
        DoceUI.Texto(new Rect(centro.x - H * 0.25f, centro.y - H * 0.04f, H * 0.5f, H * 0.08f), "NOVO RECORDE!",
                     Mathf.RoundToInt(H * 0.04f * escala * pulso), new Color(1f, 0.95f, 0.45f), DoceUI.RosaEscuro, H * 0.004f);
        GUI.matrix = antes;
    }
}
