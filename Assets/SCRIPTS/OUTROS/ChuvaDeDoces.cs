using System.Collections.Generic;
using UnityEngine;

// Doces que despencam do céu em lugares sorteados da pista, na frente do jogador.
// Antes de cair aparece uma SOMBRA no chão avisando; quando o doce encosta no chão,
// ele vira obstáculo. Quanto mais longe na pista, mais doces caem.
// Usa os mesmos doces (moldes) do GeradorDaPista. Vai no mesmo objeto dele.
public class ChuvaDeDoces : MonoBehaviour
{
    public bool ligada = true;
    public float intervaloNoComeco = 6f;     // segundos entre um doce e outro, no começo
    public float intervaloNoFim = 2.5f;      // ... e perto da chegada
    public float tempoDeAviso = 1.6f;        // quanto tempo a sombra aparece antes do doce chegar
    public float alturaDaQueda = 22f;
    public float tamanhoDoDoce = 1.8f;       // altura do doce que cai (dá pra pular)

    class DoceCaindo
    {
        public GameObject doce;
        public Transform sombra;
        public Material materialDaSombra;
        public float tamanhoDaSombra;
        public float chao;
        public float velocidade;
        public float inicio;
        public bool pousou;
        public float baseAteOPivo;     // distância do pé do doce até o pivô
    }

    readonly List<DoceCaindo> caindo = new List<DoceCaindo>();
    Transform jogador;
    RunnerController corredor;
    float proximo;
    Material matSombra;

    void Start()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p != null) { jogador = p.transform; corredor = p.GetComponent<RunnerController>(); }
        proximo = Time.time + intervaloNoComeco;
    }

    void Update()
    {
        AtualizarOsQueCaem();

        GeradorDaPista g = GeradorDaPista.Atual;
        if (!ligada || g == null || jogador == null || g.moldes.Count == 0) return;
        if (!ControleDoJogo.PodeJogar) return;
        if (Time.time < proximo) return;

        float d = Mathf.Clamp01(Mathf.InverseLerp(g.ZInicio, g.ZChegada, jogador.position.z));
        proximo = Time.time + Mathf.Lerp(intervaloNoComeco, intervaloNoFim, d) * Random.Range(0.75f, 1.25f);

        // não achou lugar? tenta de novo daqui a pouquinho (em vez de esperar o intervalo inteiro)
        if (!TentarSoltar(g)) proximo = Time.time + 0.4f;
    }

    bool TentarSoltar(GeradorDaPista g)
    {
        float velocidade = corredor != null ? corredor.forwardSpeed : 8f;
        float tempoDeQueda = Mathf.Sqrt(2f * alturaDaQueda / 40f);

        // cai uns 2,5 a 3,5 segundos na frente do jogador: dá tempo de ver a sombra e desviar
        float z = jogador.position.z + velocidade * Random.Range(2.5f, 3.5f);
        if (z > g.ZChegada - 15f) return true;   // perto da chegada: não cai mais nada

        List<int> faixas = new List<int> { 0, 1, 2 };
        for (int i = faixas.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); int t = faixas[i]; faixas[i] = faixas[j]; faixas[j] = t; }

        foreach (int f in faixas)
        {
            // não cai em cima de coletável, nem fecha a passagem junto com uma fileira
            if (!LugarSeguro(g, f, z)) continue;
            Soltar(g, f, z, tempoDeQueda);
            return true;
        }
        return false;
    }

    // Pode cair aqui se, junto com o que já tem perto, ainda sobrar pelo menos 1 faixa livre.
    bool LugarSeguro(GeradorDaPista g, int faixa, float z)
    {
        foreach (GeradorDaPista.Zona zona in g.zonas)
        {
            if (Mathf.Abs(zona.z - z) > zona.raio + 5f) continue;
            if (zona.tipo != "normal" && zona.tipo != "chuva") return false;   // portal, pular, anda, fixo
            if (zona.bloqueada[faixa]) return false;
            int livres = 0;
            for (int f = 0; f < 3; f++) if (f != faixa && !zona.bloqueada[f]) livres++;
            if (livres == 0) return false;
        }

        float x = g.XDaFaixa(faixa);
        foreach (SushiColetavel s in Object.FindObjectsByType<SushiColetavel>(FindObjectsSortMode.None))
        {
            Vector3 p = s.transform.position;
            if (Mathf.Abs(p.x - x) < g.LarguraDaFaixa * 0.6f && Mathf.Abs(p.z - z) < 6f) return false;
        }
        foreach (DoceCaindo dc in caindo)
            if (dc.doce != null && Mathf.Abs(dc.doce.transform.position.z - z) < 10f) return false;
        return true;
    }

    void Soltar(GeradorDaPista g, int faixa, float z, float tempoDeQueda)
    {
        float x = g.XDaFaixa(faixa);
        float chao = g.AlturaDoChao(x, z);

        GeradorDaPista.Molde m = g.moldes[Random.Range(0, g.moldes.Count)];
        float escala = tamanhoDoDoce / Mathf.Max(m.altura, 0.1f);
        GameObject doce = g.CriarCopia(m, x, z, escala);
        if (doce == null) return;
        doce.name = "DoceDoCeu";

        // registra pra ninguém mais (fileira/coletável) usar esse lugar
        g.zonas.Add(new GeradorDaPista.Zona { z = z, raio = 2f, tipo = "chuva",
                                              bloqueada = new[] { faixa == 0, faixa == 1, faixa == 2 } });

        DoceCaindo dc = new DoceCaindo
        {
            doce = doce,
            chao = chao,
            baseAteOPivo = doce.transform.position.y - chao,
            inicio = Time.time,
        };

        // espera o tempo de aviso lá em cima e depois cai
        doce.transform.position += Vector3.up * alturaDaQueda;
        dc.tamanhoDaSombra = g.LarguraDaFaixa * 0.7f;
        dc.sombra = CriarSombra(new Vector3(x, chao + 0.05f, z), dc.tamanhoDaSombra);
        dc.materialDaSombra = dc.sombra.GetComponent<Renderer>().material;   // cópia só dessa sombra
        dc.velocidade = 0f;
        caindo.Add(dc);
    }

    void AtualizarOsQueCaem()
    {
        for (int i = caindo.Count - 1; i >= 0; i--)
        {
            DoceCaindo dc = caindo[i];
            if (dc.doce == null) { if (dc.sombra != null) Destroy(dc.sombra.gameObject); caindo.RemoveAt(i); continue; }

            float passou = Time.time - dc.inicio;
            float tempoDeQueda = Mathf.Sqrt(2f * alturaDaQueda / 40f);
            float esperaLaEmCima = Mathf.Max(0f, tempoDeAviso - tempoDeQueda);

            // a sombra vai ficando maior e mais escura
            if (dc.sombra != null && !dc.pousou)
            {
                float k = Mathf.Clamp01(passou / tempoDeAviso);
                dc.sombra.localScale = Vector3.one * Mathf.Lerp(0.3f, 1f, k) * dc.tamanhoDaSombra;
                dc.materialDaSombra.color = new Color(0.25f, 0f, 0.12f,
                    Mathf.Lerp(0.15f, 0.55f, k) * (0.8f + 0.2f * Mathf.Sin(Time.time * 18f)));
            }

            if (dc.pousou)
            {
                // some quando já ficou bem pra trás
                if (jogador != null && dc.doce.transform.position.z < jogador.position.z - 30f)
                {
                    Destroy(dc.doce);
                    caindo.RemoveAt(i);
                }
                continue;
            }

            if (passou < esperaLaEmCima) continue;

            dc.velocidade += 40f * Time.deltaTime;
            Vector3 p = dc.doce.transform.position;
            p.y -= dc.velocidade * Time.deltaTime;

            float alvo = dc.chao + dc.baseAteOPivo;
            if (p.y <= alvo)
            {
                p.y = alvo;
                dc.pousou = true;
                if (dc.sombra != null) Destroy(dc.sombra.gameObject);
                if (dc.materialDaSombra != null) Destroy(dc.materialDaSombra);

                Vector3 ponto = new Vector3(p.x, dc.chao + 0.3f, p.z);
                Efeitos.Explosao(ponto, new Color(1f, 0.5f, 0.78f), DoceUI.Creme, 18, 5f, 0.35f);
                if (jogador != null && Mathf.Abs(jogador.position.z - p.z) < 25f) Efeitos.Tremer(0.12f, 0.25f);
            }
            dc.doce.transform.position = p;
        }
    }

    Transform CriarSombra(Vector3 lugar, float tamanho)
    {
        if (matSombra == null)
        {
            Shader s = Shader.Find("Sprites/Default");
            matSombra = new Material(s);
            matSombra.mainTexture = Bolinha();
        }

        GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = "SombraDoDoce";
        Destroy(q.GetComponent<Collider>());
        q.transform.position = lugar;
        q.transform.rotation = Quaternion.Euler(90f, 0f, 0f);   // deitado no chão
        Renderer r = q.GetComponent<Renderer>();
        r.sharedMaterial = matSombra;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        q.transform.localScale = Vector3.one * tamanho * 0.3f;
        return q.transform;
    }

    static Texture2D Bolinha()
    {
        Texture2D t = new Texture2D(64, 64, TextureFormat.RGBA32, false);
        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(31.5f, 31.5f)) / 31.5f;
                t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01((1f - d) * 2.5f)));
            }
        t.Apply();
        t.wrapMode = TextureWrapMode.Clamp;
        return t;
    }
}
