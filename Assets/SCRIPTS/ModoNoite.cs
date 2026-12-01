using UnityEngine;
using UnityEngine.Rendering;

// Deixa o jogo de noite e assustador.
// Agora dá pra ligar e desligar com o jogo rodando (menu de Opções):
// quando liga, ele guarda como estava o dia; quando desliga, devolve tudo.
// Na cena, a caixinha deste script diz como o jogo começa na primeira vez;
// depois disso vale o que o jogador escolheu nas Opções.
public class ModoNoite : MonoBehaviour
{
    [Header("Lua")]
    public Color corDaLua = new Color(0.55f, 0.6f, 1f);
    public float forcaDaLua = 0.35f;
    public float alturaDaLua = 20f;           // em graus, acima do horizonte

    [Header("Escuridão")]
    public Color luzAmbiente = new Color(0.10f, 0.06f, 0.16f);

    [Header("Neblina")]
    public bool neblina = true;
    public Color corDaNeblina = new Color(0.10f, 0.03f, 0.11f);
    public float densidadeDaNeblina = 0.018f;

    [Header("Lanterna do Toddynho")]
    public bool lanterna = true;
    public Color corDaLanterna = new Color(1f, 0.75f, 0.55f);
    public float forcaDaLanterna = 6f;
    public float alcanceDaLanterna = 20f;
    public float aberturaDaLanterna = 70f;     // em graus: quanto maior, mais larga a luz
    public float alturaDaLanterna = 2f;        // altura da "mão" que segura a lanterna
    public float inclinacaoDaLanterna = 20f;   // em graus: quanto ela aponta pra baixo, pro chão

    [Header("Luzes piscando")]
    public bool luzesPiscando = true;

    [Header("Relâmpagos")]
    public bool relampagos = true;
    public float tempoMinimoEntreRelampagos = 7f;
    public float tempoMaximoEntreRelampagos = 15f;

    Light lua;
    Light[] luzesDoMapa;
    float[] forcaOriginal;
    float[] sorteio;
    float proximoRelampago;
    float inicioDoRelampago = -10f;
    GameObject objetoLanterna;
    bool aplicado;

    // como estava o "dia", pra devolver quando desligar
    Material ceuDoDia;
    AmbientMode modoAmbienteDoDia;
    Color ambienteDoDia, ambienteMeioDoDia, ambienteChaoDoDia;
    float intensidadeAmbienteDoDia;
    bool neblinaDoDia;
    FogMode modoNeblinaDoDia;
    Color corNeblinaDoDia;
    float densidadeNeblinaDoDia;
    Light solDoDia;
    Color corDoSol;
    float forcaDoSol;
    Quaternion rotacaoDoSol;

    bool pendente;

    // Aplica no primeiro frame (e não no OnEnable), pra cena já estar
    // toda carregada quando ele procurar o jogador e as luzes.
    void OnEnable()
    {
        pendente = true;
    }

    void OnDisable()
    {
        pendente = false;
        Desfazer();
    }

    void Aplicar()
    {
        if (aplicado) return;
        aplicado = true;

        GuardarODia();

        Vector3 direcaoDaLua = Quaternion.Euler(-alturaDaLua, 0f, 0f) * Vector3.forward; // na frente do Toddynho

        // 1) céu de noite (com lua e estrelas)
        Material modelo = Resources.Load<Material>("Noite/CeuNoite");
        if (modelo != null)
        {
            Material ceu = new Material(modelo); // cópia, pra não estragar o arquivo original
            Matrix4x4 posicaoDaLua = Matrix4x4.TRS(Vector3.zero, Quaternion.LookRotation(-direcaoDaLua), Vector3.one).inverse;
            ceu.SetMatrix("moonMatrix", posicaoDaLua);
            RenderSettings.skybox = ceu;
        }

        // 2) tudo mais escuro
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = luzAmbiente;

        // 3) neblina roxa
        RenderSettings.fog = neblina;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = corDaNeblina;
        RenderSettings.fogDensity = densidadeDaNeblina;

        // 4) o "sol" vira lua; as outras luzes do mapa vão piscar
        System.Collections.Generic.List<Light> pontos = new System.Collections.Generic.List<Light>();
        lua = null;
        foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (l.type == LightType.Directional && lua == null) lua = l;
            else if (l.type == LightType.Point || l.type == LightType.Spot) pontos.Add(l);
        }
        if (lua != null)
        {
            corDoSol = lua.color;
            forcaDoSol = lua.intensity;
            rotacaoDoSol = lua.transform.rotation;

            lua.color = corDaLua;
            lua.intensity = forcaDaLua;
            lua.transform.rotation = Quaternion.LookRotation(-direcaoDaLua);
            RenderSettings.sun = lua;
        }

        luzesDoMapa = pontos.ToArray();
        forcaOriginal = new float[luzesDoMapa.Length];
        sorteio = new float[luzesDoMapa.Length];
        for (int i = 0; i < luzesDoMapa.Length; i++)
        {
            forcaOriginal[i] = luzesDoMapa[i].intensity;
            sorteio[i] = Random.Range(0f, 100f); // cada luz pisca de um jeito
        }

        // 5) lanterna que acompanha o Toddynho, pra dar pra ver a pista
        if (lanterna) CriarLanterna();

        DynamicGI.UpdateEnvironment();
        proximoRelampago = Time.unscaledTime + Random.Range(tempoMinimoEntreRelampagos, tempoMaximoEntreRelampagos);
    }

    void GuardarODia()
    {
        ceuDoDia = RenderSettings.skybox;
        modoAmbienteDoDia = RenderSettings.ambientMode;
        ambienteDoDia = RenderSettings.ambientSkyColor;
        ambienteMeioDoDia = RenderSettings.ambientEquatorColor;
        ambienteChaoDoDia = RenderSettings.ambientGroundColor;
        intensidadeAmbienteDoDia = RenderSettings.ambientIntensity;
        neblinaDoDia = RenderSettings.fog;
        modoNeblinaDoDia = RenderSettings.fogMode;
        corNeblinaDoDia = RenderSettings.fogColor;
        densidadeNeblinaDoDia = RenderSettings.fogDensity;
        solDoDia = RenderSettings.sun;
    }

    void Desfazer()
    {
        if (!aplicado) return;
        aplicado = false;

        RenderSettings.skybox = ceuDoDia;
        RenderSettings.ambientMode = modoAmbienteDoDia;
        RenderSettings.ambientSkyColor = ambienteDoDia;
        RenderSettings.ambientEquatorColor = ambienteMeioDoDia;
        RenderSettings.ambientGroundColor = ambienteChaoDoDia;
        RenderSettings.ambientIntensity = intensidadeAmbienteDoDia;
        RenderSettings.fog = neblinaDoDia;
        RenderSettings.fogMode = modoNeblinaDoDia;
        RenderSettings.fogColor = corNeblinaDoDia;
        RenderSettings.fogDensity = densidadeNeblinaDoDia;
        RenderSettings.sun = solDoDia;

        if (lua != null)
        {
            lua.color = corDoSol;
            lua.intensity = forcaDoSol;
            lua.transform.rotation = rotacaoDoSol;
        }

        if (luzesDoMapa != null)
        {
            for (int i = 0; i < luzesDoMapa.Length; i++)
                if (luzesDoMapa[i] != null) luzesDoMapa[i].intensity = forcaOriginal[i];
        }

        if (objetoLanterna != null) Destroy(objetoLanterna);
        objetoLanterna = null;

        DynamicGI.UpdateEnvironment();
    }

    void CriarLanterna()
    {
        GameObject jogador = GameObject.FindGameObjectWithTag("Player");
        if (jogador == null) return;

        // a lanterna fica na frente do Toddynho, na altura da "mão",
        // apontando pra frente e um pouco pra baixo (igual farol de carro)
        objetoLanterna = new GameObject("Lanterna");
        objetoLanterna.transform.position = jogador.transform.position + Vector3.up * alturaDaLanterna + Vector3.forward * 0.5f;
        objetoLanterna.transform.rotation = Quaternion.Euler(inclinacaoDaLanterna, 0f, 0f); // olhando pra frente (+Z)
        objetoLanterna.transform.SetParent(jogador.transform, true);

        Light luz = objetoLanterna.AddComponent<Light>();
        luz.type = LightType.Spot;            // spot = luz em formato de cone, como lanterna
        luz.color = corDaLanterna;
        luz.intensity = forcaDaLanterna;
        luz.range = alcanceDaLanterna;
        luz.spotAngle = aberturaDaLanterna;
        luz.innerSpotAngle = aberturaDaLanterna * 0.5f; // borda suave
        luz.shadows = LightShadows.None;
    }

    void Update()
    {
        if (pendente)
        {
            pendente = false;
            Aplicar();
        }

        float t = Time.unscaledTime;

        // luzes do mapa tremendo, como vela
        if (luzesPiscando && luzesDoMapa != null)
        {
            for (int i = 0; i < luzesDoMapa.Length; i++)
            {
                if (luzesDoMapa[i] == null) continue;
                float tremida = Mathf.PerlinNoise(t * 4f + sorteio[i], sorteio[i]);
                float apagao = Mathf.PerlinNoise(t * 0.7f + sorteio[i], 7f) < 0.25f ? 0.15f : 1f; // às vezes quase apaga
                luzesDoMapa[i].intensity = forcaOriginal[i] * (0.55f + 0.45f * tremida) * apagao;
            }
        }

        // relâmpago: dois clarões rápidos
        if (relampagos)
        {
            if (t >= proximoRelampago)
            {
                inicioDoRelampago = t;
                proximoRelampago = t + Random.Range(tempoMinimoEntreRelampagos, tempoMaximoEntreRelampagos);
            }

            float d = t - inicioDoRelampago;
            float clarao = (d < 0.08f) ? 1f : (d > 0.16f && d < 0.24f) ? 0.7f : 0f;

            RenderSettings.ambientLight = Color.Lerp(luzAmbiente, new Color(0.75f, 0.7f, 1f), clarao);
            if (lua != null) lua.intensity = Mathf.Lerp(forcaDaLua, 2.5f, clarao);
        }
    }
}
