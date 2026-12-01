using UnityEngine;

// Opções do jogo (volume e modo noite), salvas no PC com PlayerPrefs.
// A telinha de opções é usada pela tela inicial e pela pausa.
public static class Opcoes
{
    const string CHAVE_VOLUME = "opcoes_volume";
    const string CHAVE_NOITE = "opcoes_modo_noite";

    static Texture2D painel, botaoLargo, botaoFechar;

    // ---------- volume ----------

    public static float Volume
    {
        get { return PlayerPrefs.GetFloat(CHAVE_VOLUME, 1f); }
        set
        {
            float v = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(CHAVE_VOLUME, v);
            AudioListener.volume = v;
        }
    }

    public static void AplicarVolume()
    {
        AudioListener.volume = Volume;
    }

    // ---------- modo noite ----------

    static ModoNoite AcharModoNoite()
    {
        return Object.FindFirstObjectByType<ModoNoite>(FindObjectsInactive.Include);
    }

    // Se o jogador nunca mexeu nessa opção, vale o que está marcado na cena.
    public static bool NoiteLigada
    {
        get
        {
            if (PlayerPrefs.HasKey(CHAVE_NOITE)) return PlayerPrefs.GetInt(CHAVE_NOITE) == 1;
            ModoNoite m = AcharModoNoite();
            return m != null && m.enabled;
        }
        set
        {
            PlayerPrefs.SetInt(CHAVE_NOITE, value ? 1 : 0);
            AplicarModoNoite();
        }
    }

    public static bool TemModoNoite { get { return AcharModoNoite() != null; } }

    public static void AplicarModoNoite()
    {
        if (!PlayerPrefs.HasKey(CHAVE_NOITE)) return;   // ainda não escolheu: deixa como está na cena
        ModoNoite m = AcharModoNoite();
        if (m != null) m.enabled = PlayerPrefs.GetInt(CHAVE_NOITE) == 1;
    }

    public static void Salvar()
    {
        PlayerPrefs.Save();
    }

    // ---------- a telinha ----------

    // Desenha o painel de opções. Devolve true quando o jogador clica em fechar.
    public static bool DesenharPainel(float W, float H)
    {
        if (painel == null)
        {
            painel = DoceUI.Imagem("painel_laranja");
            botaoLargo = DoceUI.Imagem("botao_largo_rosa");
            botaoFechar = DoceUI.Imagem("botao_fechar");
        }

        bool fechar = false;

        float pw = Mathf.Min(W * 0.9f, H * 0.95f);
        float ph = H * 0.62f;
        Rect r = new Rect(W / 2f - pw / 2f, H / 2f - ph / 2f, pw, ph);
        DoceUI.Painel(r, painel);

        DoceUI.Texto(new Rect(r.x, r.y + ph * 0.06f, pw, ph * 0.15f), "OPÇÕES",
                     Mathf.RoundToInt(H * 0.065f), Color.white, DoceUI.Chocolate, H * 0.005f);

        // VOLUME
        int tamTexto = Mathf.RoundToInt(H * 0.036f);
        float y = r.y + ph * 0.27f;
        DoceUI.Texto(new Rect(r.x, y, pw, ph * 0.1f), "VOLUME  " + Mathf.RoundToInt(Volume * 100f) + "%",
                     tamTexto, DoceUI.Creme, DoceUI.Chocolate, H * 0.0035f);

        float sw = pw * 0.62f;
        Rect trilho = new Rect(W / 2f - sw / 2f, y + ph * 0.13f, sw, H * 0.025f);
        float novo = Slider(trilho, Volume, H);
        if (!Mathf.Approximately(novo, Volume)) Volume = novo;

        // MODO NOITE
        if (TemModoNoite)
        {
            y = r.y + ph * 0.52f;
            DoceUI.Texto(new Rect(r.x, y, pw, ph * 0.1f), "MODO NOITE",
                         tamTexto, DoceUI.Creme, DoceUI.Chocolate, H * 0.0035f);

            float bh = H * 0.1f;
            float bw = bh * 306f / 148f;
            bool ligada = NoiteLigada;
            if (DoceUI.Botao(new Rect(W / 2f - bw / 2f, y + ph * 0.13f, bw, bh), botaoLargo,
                             ligada ? "LIGADO" : "DESLIGADO", Mathf.RoundToInt(H * 0.034f)))
                NoiteLigada = !ligada;
        }

        // botão de fechar no canto
        float fb = H * 0.1f;
        if (DoceUI.Botao(new Rect(r.xMax - fb * 0.75f, r.y - fb * 0.25f, fb, fb), botaoFechar))
        {
            Salvar();
            fechar = true;
        }

        return fechar;
    }

    // Uma barrinha de doce que dá pra arrastar com o mouse (de 0 a 1).
    static float Slider(Rect trilho, float valor, float H)
    {
        int id = GUIUtility.GetControlID(FocusType.Passive);
        Event e = Event.current;

        // área de clique um pouco maior que a barrinha, pra ficar fácil de pegar
        Rect area = new Rect(trilho.x - H * 0.02f, trilho.y - H * 0.03f, trilho.width + H * 0.04f, trilho.height + H * 0.06f);

        switch (e.GetTypeForControl(id))
        {
            case EventType.MouseDown:
                if (e.button == 0 && area.Contains(e.mousePosition))
                {
                    GUIUtility.hotControl = id;
                    valor = Mathf.Clamp01((e.mousePosition.x - trilho.x) / trilho.width);
                    e.Use();
                }
                break;
            case EventType.MouseDrag:
                if (GUIUtility.hotControl == id)
                {
                    valor = Mathf.Clamp01((e.mousePosition.x - trilho.x) / trilho.width);
                    e.Use();
                }
                break;
            case EventType.MouseUp:
                if (GUIUtility.hotControl == id)
                {
                    GUIUtility.hotControl = 0;
                    e.Use();
                }
                break;
        }

        float borda = H * 0.005f;
        float bh = trilho.height;
        DoceUI.Arredondado(new Rect(trilho.x - borda, trilho.y - borda, trilho.width + borda * 2f, bh + borda * 2f),
                           DoceUI.Chocolate, (bh + borda * 2f) / 2f);
        DoceUI.Arredondado(trilho, new Color(1f, 0.85f, 0.92f, 0.35f), bh / 2f);
        if (valor > 0.01f)
            DoceUI.Arredondado(new Rect(trilho.x, trilho.y, Mathf.Max(bh, trilho.width * valor), bh),
                               new Color(1f, 0.42f, 0.72f), bh / 2f);

        // bolinha
        float rb = bh * 1.9f;
        float cx = trilho.x + trilho.width * valor;
        bool emCima = area.Contains(e.mousePosition) || GUIUtility.hotControl == id;
        if (emCima) rb *= 1.12f;
        DoceUI.Arredondado(new Rect(cx - rb / 2f - borda, trilho.center.y - rb / 2f - borda, rb + borda * 2f, rb + borda * 2f),
                           DoceUI.Chocolate, rb / 2f + borda);
        DoceUI.Arredondado(new Rect(cx - rb / 2f, trilho.center.y - rb / 2f, rb, rb), DoceUI.Creme, rb / 2f);

        return valor;
    }
}
