using UnityEngine;

// Os personagens que dá pra escolher: a mesma lula em cores diferentes,
// e cada uma coleta um doce diferente.
//
// Como a cor muda: a textura da lula (T_Squid) é uma "paleta" de 16x4 pixels.
// A gente monta uma cópia dessa paleta trocando só os tons de roxo pela cor
// do personagem (girando o "matiz" da cor) e coloca no material da lula.
public static class Personagens
{
    public class Personagem
    {
        public string nome;
        public float giroDaCor;        // quanto gira o matiz do roxo (em graus)
        public float saturacao;        // 1 = igual; maior = cor mais forte
        public int conjuntoDeColetavel; // qual lista de doces do GeradorDaPista
        public string coletavelPlural; // aparece no placar: "SUSHIS 3 / 18"
        public Color corDoBotao;
    }

    public static readonly Personagem[] Todos =
    {
        new Personagem { nome = "Lula Uva",     giroDaCor =    0f, saturacao = 1.0f, conjuntoDeColetavel = 0,
                         coletavelPlural = "SUSHIS",  corDoBotao = new Color(0.85f, 0.63f, 0.87f) },
        new Personagem { nome = "Lula Morango", giroDaCor =   58f, saturacao = 1.6f, conjuntoDeColetavel = 1,
                         coletavelPlural = "BALAS",   corDoBotao = new Color(0.9f, 0.45f, 0.52f) },
        new Personagem { nome = "Lula Menta",   giroDaCor = -140f, saturacao = 1.5f, conjuntoDeColetavel = 2,
                         coletavelPlural = "COOKIES", corDoBotao = new Color(0.5f, 0.88f, 0.72f) },
        new Personagem { nome = "Lula Mirtilo", giroDaCor =  -92f, saturacao = 1.6f, conjuntoDeColetavel = 3,
                         coletavelPlural = "DONUTS",  corDoBotao = new Color(0.48f, 0.7f, 0.9f) },
    };

    const string CHAVE = "personagem_escolhido";

    public static int Indice
    {
        get { return Mathf.Clamp(PlayerPrefs.GetInt(CHAVE, 0), 0, Todos.Length - 1); }
        set { PlayerPrefs.SetInt(CHAVE, ((value % Todos.Length) + Todos.Length) % Todos.Length); }
    }

    public static Personagem Atual { get { return Todos[Indice]; } }

    // ---------- cor da lula ----------

    // paleta original da lula (T_Squid.png), linha de baixo primeiro, como a Unity lê
    static readonly byte[] paletaOriginal =
    {
        200,210,178, 200,210,178, 124,106,136, 124,106,136, 95,81,113, 95,81,113, 218,160,223, 218,160,223, 76,64,82, 76,64,82, 204,125,149, 204,125,149, 255,242,99, 255,242,99, 99,205,255, 99,205,255,
        200,210,178, 200,210,178, 124,106,136, 124,106,136, 95,81,113, 95,81,113, 218,160,223, 218,160,223, 76,64,82, 76,64,82, 204,125,149, 204,125,149, 255,242,99, 255,242,99, 99,205,255, 99,205,255,
        200,210,178, 200,210,178, 124,106,136, 124,106,136, 95,81,113, 95,81,113, 218,160,223, 218,160,223, 76,64,82, 76,64,82, 54,47,55, 54,47,55, 249,248,242, 249,248,242, 41,41,57, 41,41,57,
        200,210,178, 200,210,178, 124,106,136, 124,106,136, 95,81,113, 95,81,113, 218,160,223, 218,160,223, 76,64,82, 76,64,82, 54,47,55, 54,47,55, 249,248,242, 249,248,242, 41,41,57, 41,41,57,
    };

    static Texture2D[] paletas = new Texture2D[Todos.Length];

    static Texture2D Paleta(int indice)
    {
        if (paletas[indice] != null) return paletas[indice];

        Personagem p = Todos[indice];
        Texture2D t = new Texture2D(16, 4, TextureFormat.RGBA32, false);
        t.filterMode = FilterMode.Bilinear;
        t.wrapMode = TextureWrapMode.Clamp;

        for (int i = 0; i < 64; i++)
        {
            Color c = new Color(paletaOriginal[i * 3] / 255f, paletaOriginal[i * 3 + 1] / 255f, paletaOriginal[i * 3 + 2] / 255f);
            float h, s, v;
            Color.RGBToHSV(c, out h, out s, out v);
            float graus = h * 360f;

            // só os roxos do corpo mudam (olhos, bochechas e detalhes ficam iguais)
            if (graus >= 255f && graus <= 300f && s > 0.12f)
            {
                h = Mathf.Repeat(graus + p.giroDaCor, 360f) / 360f;
                s = Mathf.Clamp01(s * p.saturacao);
                c = Color.HSVToRGB(h, s, v);
            }
            t.SetPixel(i % 16, i / 16, c);
        }
        t.Apply();
        paletas[indice] = t;
        return t;
    }

    // Pinta a lula (e todas as versões de LOD dela) com a cor do personagem.
    public static void AplicarCor(GameObject raiz, int indice)
    {
        if (raiz == null) return;
        Texture2D paleta = Paleta(indice);
        foreach (Renderer r in raiz.GetComponentsInChildren<Renderer>(true))
        {
            Material[] mats = r.sharedMaterials;
            bool mudou = false;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null || !EhMaterialDaLula(mats[i])) continue;
                Material m = new Material(mats[i]);
                m.name = "M_Squid_" + Todos[indice].nome;
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", paleta);
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", paleta);
                mats[i] = m;
                mudou = true;
            }
            if (mudou) r.sharedMaterials = mats;
        }
    }

    static bool EhMaterialDaLula(Material m)
    {
        return m.name.StartsWith("M_Squid");
    }

    public static void AplicarNoJogador()
    {
        GameObject jogador = GameObject.FindGameObjectWithTag("Player");
        AplicarCor(jogador, Indice);
    }
}
