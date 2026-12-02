using UnityEngine;

// Um sushi que o Toddynho pode pegar. Ele sobe e desce bem devagarinho;
// quando o Toddynho passa perto, ele dá um "pulinho", some e conta no placar.
public class SushiColetavel : MonoBehaviour
{
    public float raioParaPegar = 2f;      // quão perto o Toddynho precisa passar
    public float alturaParaPegar = 5f;    // diferença de altura máxima (menor = tem que pular pra pegar)
    public float alturaDoBalanco = 0.2f;     // quanto sobe e desce
    public float velocidadeDoBalanco = 1.5f; // quão rápido sobe e desce
    public bool brilho = true;               // auréola brilhante atrás, pra ver de longe
    public float tamanhoDoBrilho = 2.6f;

    static Material materialDoBrilho;
    Transform aureola;
    Transform cameraDoJogo;

    Transform jogador;
    Vector3 posicaoInicial;
    Vector3 tamanhoInicial;
    float atraso;
    bool pego;
    float horaQuePegou;

    void Start()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p != null) jogador = p.transform;
        posicaoInicial = transform.position;
        tamanhoInicial = transform.localScale;
        atraso = Random.Range(0f, 6f); // cada sushi balança num ritmo
        GerenciadorDeSushis.Registrar();
        if (brilho) CriarBrilho();
    }

    // um "sol" macio atrás do doce, sempre virado pra câmera e pulsando
    void CriarBrilho()
    {
        if (materialDoBrilho == null)
        {
            Texture2D t = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(31.5f, 31.5f)) / 31.5f;
                    float centro = Mathf.Clamp01(1f - d);
                    float anel = Mathf.Clamp01(1f - Mathf.Abs(d - 0.72f) * 9f) * 0.6f;   // anelzinho na borda
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(centro * centro * 0.9f + anel)));
                }
            t.Apply();
            t.wrapMode = TextureWrapMode.Clamp;
            materialDoBrilho = new Material(Shader.Find("Sprites/Default"));
            materialDoBrilho.mainTexture = t;
            materialDoBrilho.color = new Color(1f, 0.93f, 0.45f, 0.9f);   // amarelinho dourado
            materialDoBrilho.renderQueue = 3100;
        }

        GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = "Brilho";
        Destroy(q.GetComponent<Collider>());
        q.transform.SetParent(transform, false);
        q.transform.localScale = Vector3.one * tamanhoDoBrilho;
        Renderer r = q.GetComponent<Renderer>();
        r.sharedMaterial = materialDoBrilho;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        aureola = q.transform;

        if (Camera.main != null) cameraDoJogo = Camera.main.transform;
    }

    void LateUpdate()
    {
        if (aureola == null || cameraDoJogo == null) return;
        // de frente pra câmera, um pouco atrás do doce (pra não cobrir ele)
        aureola.rotation = cameraDoJogo.rotation;
        aureola.position = transform.position + cameraDoJogo.forward * 0.7f;
        float pulso = 1f + 0.12f * Mathf.Sin((Time.time + atraso) * 4f);
        aureola.localScale = Vector3.one * tamanhoDoBrilho * pulso;
    }

    void Update()
    {
        if (pego)
        {
            // animação de "pegou!": cresce, sobe e some
            float d = Time.time - horaQuePegou;
            transform.localScale = tamanhoInicial * (1f + d * 4f) * Mathf.Max(0f, 1f - d * 5f);
            transform.position += Vector3.up * 6f * Time.deltaTime;
            if (d > 0.2f) Destroy(gameObject);
            return;
        }

        transform.position = posicaoInicial + Vector3.up * Mathf.Sin((Time.time + atraso) * velocidadeDoBalanco) * alturaDoBalanco;

        if (jogador == null) return;
        Vector3 diferenca = jogador.position - transform.position;
        float alturaDiferente = Mathf.Abs(diferenca.y);
        diferenca.y = 0f; // olha só a distância "no chão"
        if (diferenca.magnitude < raioParaPegar && alturaDiferente < alturaParaPegar)
        {
            pego = true;
            horaQuePegou = Time.time;
            GerenciadorDeSushis.Pegou();

            // estourinho de brilho + tremidinha bem leve
            Efeitos.Explosao(transform.position, new Color(1f, 0.6f, 0.45f), Color.white, 14, 4f, 0.25f);
            Efeitos.Tremer(0.04f, 0.12f);
        }
    }
}
