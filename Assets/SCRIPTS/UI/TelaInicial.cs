using UnityEngine;

// Tela inicial: o mapa fica parado no fundo, com o título e os botões de doce por cima.
public class TelaInicial : MonoBehaviour
{
    [Header("Textos")]
    public string titulo = "TODDYNHO";
    public string subtitulo = "Corrida na Terra dos Doces";
    public string avisoEmbaixo = "Aperte ENTER ou clique em JOGAR";

    // "static" = continua lembrando mesmo quando a fase recomeça.
    // Assim, depois de bater, o jogo volta direto pra corrida (sem mostrar o menu de novo).
    public static bool jogoComecou = false;

    bool aberta;
    bool ajudaAberta;
    bool opcoesAbertas;
    bool escolhendo;            // tela "ESCOLHA SUA LULA"
    int escolhido;
    PreviewDaLula previa;

    Texture2D fundo, escurecer, botaoLargo, botaoAjuda, botaoOpcoes, botaoSair, painel, botaoFechar;

    void Awake()
    {
        fundo = DoceUI.Gradiente(new Color(1f, 0.55f, 0.78f, 0.55f), new Color(0.45f, 0.18f, 0.08f, 0.55f));
        escurecer = DoceUI.Cor(new Color(0.2f, 0.05f, 0.1f, 0.55f));
        botaoLargo = DoceUI.Imagem("botao_largo_rosa");
        botaoAjuda = DoceUI.Imagem("botao_ajuda");
        botaoOpcoes = DoceUI.Imagem("botao_opcoes");
        botaoSair = DoceUI.Imagem("botao_sair");
        painel = DoceUI.Imagem("painel_laranja");
        botaoFechar = DoceUI.Imagem("botao_fechar");

        aberta = !jogoComecou;
        Time.timeScale = aberta ? 0f : 1f; // 0 = tudo congelado esperando o "Jogar"
    }

    void Start()
    {
        escolhido = Personagens.Indice;   // (a cor da lula é aplicada pelo ControleDoJogo)
    }

    // JOGAR -> abre a escolha de personagem
    void AbrirEscolha()
    {
        escolhendo = true;
        ajudaAberta = false;
        opcoesAbertas = false;
        escolhido = Personagens.Indice;
        if (previa == null) previa = PreviewDaLula.Criar();
    }

    void Trocar(int passo)
    {
        escolhido = ((escolhido + passo) % Personagens.Todos.Length + Personagens.Todos.Length) % Personagens.Todos.Length;
        Personagens.Indice = escolhido;
        Personagens.AplicarNoJogador();
    }

    void Comecar()
    {
        Personagens.Indice = escolhido;
        Personagens.AplicarNoJogador();
        GeradorDaPista.TrocarColetaveis();   // os doces da pista viram os do personagem escolhido

        aberta = false;
        ajudaAberta = false;
        opcoesAbertas = false;
        escolhendo = false;
        if (previa != null) Destroy(previa.gameObject);
        jogoComecou = true;
        Opcoes.Salvar();
        ControleDoJogo.IniciarContagem();   // "3, 2, 1, VAI!"
    }

    void Sair()
    {
        Opcoes.Salvar();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void OnGUI()
    {
        if (!aberta) return;
        GUI.depth = -10;

        float W = Screen.width;
        float H = Screen.height;
        float t = Time.unscaledTime;

        // teclado
        Event e = Event.current;
        if (e.type == EventType.KeyDown && escolhendo)
        {
            if (e.keyCode == KeyCode.Escape) { escolhendo = false; e.Use(); }
            else if (e.keyCode == KeyCode.LeftArrow || e.keyCode == KeyCode.A) { Trocar(-1); e.Use(); }
            else if (e.keyCode == KeyCode.RightArrow || e.keyCode == KeyCode.D) { Trocar(1); e.Use(); }
            else if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) { Comecar(); e.Use(); return; }
        }
        else if (e.type == EventType.KeyDown)
        {
            if (e.keyCode == KeyCode.Escape && (ajudaAberta || opcoesAbertas))
            {
                ajudaAberta = false;
                opcoesAbertas = false;
                Opcoes.Salvar();
                e.Use();
            }
            else if ((e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) && !opcoesAbertas)
            {
                AbrirEscolha();
                e.Use();
                return;
            }
        }

        // fundo rosinha por cima do mapa
        GUI.DrawTexture(new Rect(0, 0, W, H), fundo);

        // título balançando
        float balanco = Mathf.Sin(t * 2f) * H * 0.012f;
        Matrix4x4 antes = GUI.matrix;
        GUIUtility.RotateAroundPivot(-4f + Mathf.Sin(t * 1.3f) * 1.2f, new Vector2(W / 2f, H * 0.25f));
        DoceUI.Texto(new Rect(0, H * 0.12f + balanco, W, H * 0.22f), titulo,
                     Mathf.RoundToInt(H * 0.17f), Color.white, DoceUI.Chocolate, H * 0.009f);
        GUI.matrix = antes;

        DoceUI.Texto(new Rect(0, H * 0.33f, W, H * 0.08f), subtitulo,
                     Mathf.RoundToInt(H * 0.055f), DoceUI.Creme, DoceUI.Chocolate, H * 0.005f);

        if (escolhendo)
        {
            DesenharEscolha(W, H);
        }
        else if (ajudaAberta)
        {
            DesenharAjuda(W, H);
        }
        else if (opcoesAbertas)
        {
            GUI.DrawTexture(new Rect(0, 0, W, H), escurecer);
            if (Opcoes.DesenharPainel(W, H)) opcoesAbertas = false;
        }
        else
        {
            // recorde, logo abaixo do subtítulo
            if (Recordes.MelhorSushis > 0)
            {
                string recorde = "RECORDE: " + Recordes.MelhorSushis + " doces";
                if (Recordes.TemTempo) recorde += "   |   MELHOR TEMPO: " + Recordes.Formatar(Recordes.MelhorTempo);
                DoceUI.Texto(new Rect(0, H * 0.405f, W, H * 0.05f), recorde,
                             Mathf.RoundToInt(H * 0.03f), Color.white, DoceUI.Chocolate, H * 0.003f);
            }

            // botão JOGAR (pulsando)
            float bw = H * 0.5f;
            float bh = bw * 148f / 306f;
            Rect rJogar = new Rect(W / 2f - bw / 2f, H * 0.47f, bw, bh);
            if (DoceUI.Botao(rJogar, botaoLargo, "JOGAR", Mathf.RoundToInt(H * 0.08f), Mathf.Sin(t * 4f) * 0.03f))
                AbrirEscolha();

            // botões redondos: ajuda, opções e sair
            float rb = H * 0.12f;
            float passo = rb + H * 0.035f;
            float y = rJogar.yMax + H * 0.045f;
            if (DoceUI.Botao(new Rect(W / 2f - passo - rb / 2f, y, rb, rb), botaoAjuda)) ajudaAberta = true;
            if (DoceUI.Botao(new Rect(W / 2f - rb / 2f, y, rb, rb), botaoOpcoes)) opcoesAbertas = true;
            if (DoceUI.Botao(new Rect(W / 2f + passo - rb / 2f, y, rb, rb), botaoSair)) Sair();

            // aviso piscando
            float alfa = 0.55f + 0.45f * Mathf.Sin(t * 3f);
            DoceUI.Texto(new Rect(0, H * 0.9f, W, H * 0.06f), avisoEmbaixo,
                         Mathf.RoundToInt(H * 0.035f), new Color(1, 1, 1, alfa), DoceUI.Chocolate, H * 0.003f);
        }
    }

    // ---------- ESCOLHA SUA LULA ----------
    void DesenharEscolha(float W, float H)
    {
        GUI.DrawTexture(new Rect(0, 0, W, H), escurecer);

        float pw = Mathf.Min(W * 0.92f, H * 1.05f);
        float ph = H * 0.8f;
        Rect r = new Rect(W / 2f - pw / 2f, H * 0.12f, pw, ph);
        DoceUI.Painel(r, painel);

        DoceUI.Texto(new Rect(r.x, r.y + H * 0.03f, pw, H * 0.08f), "ESCOLHA SUA LULA",
                     Mathf.RoundToInt(H * 0.06f), Color.white, DoceUI.Chocolate, H * 0.005f);

        Personagens.Personagem p = Personagens.Todos[escolhido];

        // lula girando
        float tam = H * 0.33f;
        Rect rPrevia = new Rect(W / 2f - tam / 2f, r.y + H * 0.11f, tam, tam);
        DoceUI.Arredondado(rPrevia, new Color(1f, 1f, 1f, 0.18f), tam * 0.12f);
        if (previa != null)
        {
            previa.MostrarCor(escolhido);
            if (previa.Imagem != null) GUI.DrawTexture(rPrevia, previa.Imagem, ScaleMode.ScaleToFit, true);
        }

        // setas pra trocar
        float bh = H * 0.1f, bw = bh * 1.1f;
        float yb = rPrevia.center.y - bh / 2f;
        if (DoceUI.Botao(new Rect(rPrevia.x - bw - H * 0.03f, yb, bw, bh), botaoLargo, "<", Mathf.RoundToInt(H * 0.06f))) Trocar(-1);
        if (DoceUI.Botao(new Rect(rPrevia.xMax + H * 0.03f, yb, bw, bh), botaoLargo, ">", Mathf.RoundToInt(H * 0.06f))) Trocar(1);

        // nome e o que ela coleta
        float y = rPrevia.yMax + H * 0.005f;
        DoceUI.Texto(new Rect(r.x, y, pw, H * 0.07f), p.nome.ToUpper(),
                     Mathf.RoundToInt(H * 0.055f), p.corDoBotao, DoceUI.Chocolate, H * 0.005f);
        DoceUI.Texto(new Rect(r.x, y + H * 0.058f, pw, H * 0.05f), "Coleta: " + p.coletavelPlural.ToLower(),
                     Mathf.RoundToInt(H * 0.033f), DoceUI.Creme, DoceUI.Chocolate, H * 0.003f);

        // bolinhas mostrando qual é (dá pra clicar)
        int n = Personagens.Todos.Length;
        float bola = H * 0.03f, passo = bola * 1.6f;
        float x0 = W / 2f - (n - 1) * passo / 2f;
        for (int i = 0; i < n; i++)
        {
            float s = i == escolhido ? bola * 1.35f : bola;
            Rect rb = new Rect(x0 + i * passo - s / 2f, y + H * 0.125f - s / 2f, s, s);
            DoceUI.Arredondado(new Rect(rb.x - 2, rb.y - 2, rb.width + 4, rb.height + 4), DoceUI.Chocolate, s / 2f + 2);
            DoceUI.Arredondado(rb, Personagens.Todos[i].corDoBotao, s / 2f);
            if (Event.current.type == EventType.MouseDown && rb.Contains(Event.current.mousePosition))
            {
                Trocar(i - escolhido);
                Event.current.Use();
            }
        }

        // JOGAR!
        float jw = H * 0.3f, jh = jw * 148f / 306f;
        if (DoceUI.Botao(new Rect(W / 2f - jw / 2f, r.yMax - jh - H * 0.03f, jw, jh), botaoLargo, "JOGAR!",
                         Mathf.RoundToInt(H * 0.05f), Mathf.Sin(Time.unscaledTime * 4f) * 0.03f))
            Comecar();

        float fb = H * 0.1f;
        if (DoceUI.Botao(new Rect(r.xMax - fb * 0.75f, r.y - fb * 0.25f, fb, fb), botaoFechar))
            escolhendo = false;
    }

    void DesenharAjuda(float W, float H)
    {
        GUI.DrawTexture(new Rect(0, 0, W, H), escurecer);

        float pw = Mathf.Min(W * 0.9f, H * 1.0f);
        float ph = H * 0.56f;
        Rect r = new Rect(W / 2f - pw / 2f, H * 0.41f, pw, ph);
        DoceUI.Painel(r, painel);

        DoceUI.Texto(new Rect(r.x, r.y + ph * 0.05f, pw, ph * 0.14f), "COMO JOGAR",
                     Mathf.RoundToInt(H * 0.055f), Color.white, DoceUI.Chocolate, H * 0.005f);

        string[] linhas =
        {
            "A / D  ou  setas  -  trocar de pista",
            "ESPAÇO  ou  W  -  pular",
            "S  ou  seta pra baixo  -  rolar",
            "ESC  -  pausar",
            "Pegue TODOS os doces da sua lula",
            "e desvie dos doces até a chegada!"
        };
        float y = r.y + ph * 0.21f;
        foreach (string l in linhas)
        {
            DoceUI.Texto(new Rect(r.x, y, pw, ph * 0.1f), l,
                         Mathf.RoundToInt(H * 0.032f), DoceUI.Creme, DoceUI.Chocolate, H * 0.003f);
            y += ph * 0.115f;
        }

        float fb = H * 0.1f;
        if (DoceUI.Botao(new Rect(r.xMax - fb * 0.75f, r.y - fb * 0.25f, fb, fb), botaoFechar))
            ajudaAberta = false;
    }
}
