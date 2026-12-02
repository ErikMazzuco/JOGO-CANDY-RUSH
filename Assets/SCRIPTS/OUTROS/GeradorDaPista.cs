using System.Collections.Generic;
using UnityEngine;

// Monta uma pista DIFERENTE a cada partida.
//
// 1) Obstáculos: os obstáculos que já estão na cena viram "moldes" (são escondidos)
//    e o gerador sorteia fileiras novas com cópias deles.
//    Tipos novos: PORTAL de bengala (tem que ROLAR), FILEIRA BAIXA nas 3 faixas
//    (tem que PULAR) e DOCE QUE ANDA de um lado pro outro.
// 2) Dificuldade: quanto mais longe, mais perto ficam as fileiras e mais aparecem
//    os obstáculos especiais. A velocidade também sobe um pouquinho por segundo.
// 3) Coletáveis: sorteados nas faixas livres (alguns em cima dos obstáculos),
//    usando os doces do personagem escolhido (sushi, bala, cookie, donut).
// 4) Visual: meio-fio de bengala nas bordas e marcação entre as faixas.
//
// Vai num objeto da cena (o menu Candy Rush > 8 cria e preenche).
public class GeradorDaPista : MonoBehaviour
{
    [System.Serializable]
    public class ConjuntoDeColetaveis
    {
        public string nome;
        public GameObject[] modelos;
    }

    [Header("Coletáveis de cada personagem (o menu Candy Rush > 8 preenche)")]
    public ConjuntoDeColetaveis[] coletaveis;
    [Tooltip("0 = a mesma quantidade de sushis que tinha na cena")]
    public int quantidadeDeColetaveis = 0;
    [Range(0f, 1f)] public float chanceEmCimaDoObstaculo = 0.25f;

    [Header("Obstáculos")]
    public bool sortearObstaculos = true;
    public float distanciaDaLargada = 45f;
    public float espacoNoComeco = 30f;          // distância entre fileiras no começo
    public float espacoNoFim = 17f;             // ... e perto da chegada
    [Range(0f, 1f)] public float chanceDeDuasFaixasNoComeco = 0.15f;
    [Range(0f, 1f)] public float chanceDeDuasFaixasNoFim = 0.5f;
    [Range(0f, 1f)] public float chanceDeEspecialNoComeco = 0.12f;
    [Range(0f, 1f)] public float chanceDeEspecialNoFim = 0.4f;

    [Header("Velocidade aumentando com o tempo")]
    public float aumentoPorSegundo = 0.06f;
    public float velocidadeMaxima = 16f;

    [Header("Visual da pista")]
    public bool meioFioDeBengala = true;
    public bool marcarFaixas = true;

    // ---------- coisas que a ChuvaDeDoces e outros usam ----------

    public static GeradorDaPista Atual { get; private set; }

    public class Zona
    {
        public float z;
        public float raio;          // ocupa de z-raio até z+raio
        public bool[] bloqueada = new bool[3];
        public GameObject[] objetos = new GameObject[3];
        public string tipo;
    }
    public readonly List<Zona> zonas = new List<Zona>();

    public class Molde
    {
        public GameObject objeto;
        public Vector3 deslocamento;   // da base (pé, centro) até a posição do objeto
        public Vector3 escala;
        public Quaternion rotacao;
        public float altura;
        public bool ehGoma;
    }
    public readonly List<Molde> moldes = new List<Molde>();

    public float CentroX { get; private set; }
    public float LarguraDaFaixa { get; private set; }
    public float ZInicio { get; private set; }
    public float ZChegada { get; private set; }

    RunnerController corredor;
    Transform grupo;
    readonly List<SushiColetavel> coletaveisCriados = new List<SushiColetavel>();
    readonly List<GameObject> modelosDoFallback = new List<GameObject>();
    int conjuntoUsado = -1;

    Material matBengala, matWafer, matFaixa;

    // ------------------------------------------------------------------

    void Awake()
    {
        Atual = this;

        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p != null) corredor = p.GetComponent<RunnerController>();
        if (corredor == null) { Debug.LogWarning("GeradorDaPista: não achei o jogador (RunnerController)."); enabled = false; return; }

        CentroX = corredor.transform.position.x;
        LarguraDaFaixa = corredor.laneDistance;
        ZInicio = corredor.transform.position.z + distanciaDaLargada;

        GerenciadorDeSushis g = Object.FindFirstObjectByType<GerenciadorDeSushis>();
        ZChegada = g != null ? g.zDaChegada : ZInicio + 500f;
        if (g != null) velocidadeMaxima = g.velocidadeMaxima;

        grupo = new GameObject("PISTA_SORTEADA").transform;

        int quantosTinha = GuardarColetaveisDaCena();
        if (sortearObstaculos) GuardarMoldes();

        if (sortearObstaculos && moldes.Count > 0) SortearObstaculos();
        Physics.SyncTransforms();   // os obstáculos novos passam a "existir" pros raios de detecção
        SortearColetaveis(quantidadeDeColetaveis > 0 ? quantidadeDeColetaveis : Mathf.Max(quantosTinha, 10));

        if (meioFioDeBengala || marcarFaixas) DecorarPista();
    }

    void OnDestroy()
    {
        if (Atual == this) Atual = null;
    }

    void Update()
    {
        // fica um pouquinho mais rápido a cada segundo
        if (corredor != null && corredor.enabled && ControleDoJogo.PodeJogar)
            corredor.forwardSpeed = Mathf.Min(corredor.forwardSpeed + aumentoPorSegundo * Time.deltaTime, velocidadeMaxima);
    }

    // quanto o chão sobe por metro ali (positivo = subida)
    float Subida(float x, float z)
    {
        return (AlturaDoChao(x, z + 6f) - AlturaDoChao(x, z - 6f)) / 12f;
    }

    // Na subida o chão "vem ao encontro" da lula durante o pulo: o obstáculo precisa ser mais baixo.
    float EscalaPelaSubida(float x, float z)
    {
        float subida = Subida(x, z);
        if (subida <= 0.04f) return 1f;
        return Mathf.Clamp(1f - (subida - 0.04f) * 5f, 0.5f, 1f);
    }

    float Dificuldade(float z)
    {
        return Mathf.Clamp01(Mathf.InverseLerp(ZInicio, ZChegada, z));
    }

    public float XDaFaixa(int faixa)
    {
        return CentroX + (faixa - 1) * LarguraDaFaixa;
    }

    // ------------------------------------------------------------------
    //  GUARDAR O QUE JÁ ESTAVA NA CENA
    // ------------------------------------------------------------------

    int GuardarColetaveisDaCena()
    {
        int n = 0;
        foreach (SushiColetavel s in Object.FindObjectsByType<SushiColetavel>(FindObjectsSortMode.None))
        {
            if (s.transform.childCount > 0) modelosDoFallback.Add(s.transform.GetChild(0).gameObject);
            s.gameObject.SetActive(false);   // desligado: nem conta no placar
            n++;
        }
        foreach (Coletavel c in Object.FindObjectsByType<Coletavel>(FindObjectsSortMode.None))
        {
            c.gameObject.SetActive(false);
            n++;
        }
        return n;
    }

    void GuardarMoldes()
    {
        foreach (Obstaculo o in Object.FindObjectsByType<Obstaculo>(FindObjectsSortMode.None))
        {
            if (o.transform.parent != null && o.transform.parent.GetComponentInParent<Obstaculo>() != null) continue;
            Bounds b;
            if (!Limites(o.gameObject, out b)) continue;

            // pirulitos/ursos que tombam ficam onde estão; a região onde caem fica reservada
            if (o.GetComponentInParent<PirulitoCaindo>() != null)
            {
                zonas.Add(new Zona { z = b.center.z, raio = 4f, tipo = "fixo", bloqueada = new[] { true, true, true } });
                continue;
            }

            if (Mathf.Abs(b.center.x - CentroX) > LarguraDaFaixa * 1.7f) continue;  // fora da pista
            if (b.center.z < corredor.transform.position.z || b.center.z > ZChegada + 5f) continue;

            bool grandeDemais = b.size.y > 4f || Mathf.Max(b.size.x, b.size.z) > LarguraDaFaixa * 1.3f;
            bool estatico = false;
            foreach (Renderer r in o.GetComponentsInChildren<Renderer>()) if (r.isPartOfStaticBatch) estatico = true;
            if (grandeDemais || estatico)
            {
                // fica onde está: marca as faixas que ele ocupa
                Zona fixa = new Zona { z = b.center.z, raio = b.extents.z + 1f, tipo = "fixo" };
                for (int f = 0; f < 3; f++)
                    fixa.bloqueada[f] = Mathf.Abs(XDaFaixa(f) - b.center.x) < b.extents.x + LarguraDaFaixa * 0.4f;
                zonas.Add(fixa);
                continue;
            }

            Molde m = new Molde
            {
                objeto = o.gameObject,
                deslocamento = o.transform.position - new Vector3(b.center.x, b.min.y, b.center.z),
                escala = o.transform.lossyScale,
                rotacao = o.transform.rotation,
                altura = b.size.y,
                ehGoma = o.name.ToLower().Contains("gummy")
            };
            moldes.Add(m);
            o.gameObject.SetActive(false);
        }
    }

    // ------------------------------------------------------------------
    //  OBSTÁCULOS
    // ------------------------------------------------------------------

    void SortearObstaculos()
    {
        float z = ZInicio;
        int fileira = 0;
        float zFim = ZChegada - 25f;

        while (z < zFim)
        {
            // perto de algo que ficou fixo (pirulito que tomba, obstáculo grande)? pula um pouco
            if (zonas.Exists(zz => zz.tipo == "fixo" && Mathf.Abs(zz.z - z) < zz.raio + 7f))
            {
                z += 4f;
                continue;
            }

            float d = Dificuldade(z);
            float chanceEspecial = fileira < 2 ? 0f : Mathf.Lerp(chanceDeEspecialNoComeco, chanceDeEspecialNoFim, d);

            if (Random.value < chanceEspecial)
            {
                float r = Random.value;
                if (r < 0.4f) CriarPortal(z);
                else if (r < 0.7f) CriarFileiraDePular(z);
                else CriarDoceQueAnda(z, d);
            }
            else
            {
                int quantas = Random.value < Mathf.Lerp(chanceDeDuasFaixasNoComeco, chanceDeDuasFaixasNoFim, d) ? 2 : 1;
                CriarFileiraNormal(z, quantas);
            }

            z += Mathf.Lerp(espacoNoComeco, espacoNoFim, d) + Random.Range(-3f, 3f);
            fileira++;
        }
    }

    void CriarFileiraNormal(float z, int quantas)
    {
        List<int> faixas = new List<int> { 0, 1, 2 };
        Embaralhar(faixas);
        Zona zona = new Zona { z = z, raio = 2.5f, tipo = "normal" };
        for (int i = 0; i < quantas; i++)
        {
            float x = XDaFaixa(faixas[i]);
            GameObject o = CriarCopia(MoldeSorteado(false), x, z, EscalaPelaSubida(x, z));
            if (o != null)
            {
                zona.bloqueada[faixas[i]] = true;
                zona.objetos[faixas[i]] = o;
            }
        }
        zonas.Add(zona);
    }

    // doces baixinhos nas 3 faixas: só passa pulando
    void CriarFileiraDePular(float z)
    {
        Zona zona = new Zona { z = z, raio = 2.5f, tipo = "pular" };
        for (int f = 0; f < 3; f++)
        {
            Molde m = MoldeSorteado(false);
            float escala = 1f / Mathf.Max(m.altura, 0.1f) * EscalaPelaSubida(XDaFaixa(f), z);   // 1 metro (menos na subida)
            if (CriarCopia(m, XDaFaixa(f), z, escala) != null) zona.bloqueada[f] = true;
        }
        zonas.Add(zona);
    }

    // um doce que anda de um lado pro outro da pista
    void CriarDoceQueAnda(float z, float d)
    {
        GameObject o = CriarCopia(MoldeSorteado(true), CentroX, z, 1f);
        if (o == null) return;
        ObstaculoQueAnda anda = o.AddComponent<ObstaculoQueAnda>();
        anda.centroX = CentroX;
        anda.distancia = LarguraDaFaixa;
        anda.velocidade = Mathf.Lerp(1.1f, 1.9f, d);
        zonas.Add(new Zona { z = z, raio = 4f, tipo = "anda", bloqueada = new[] { true, true, true } });
    }

    // portal de bengala com uma placa de wafer: em pé bate, ROLANDO passa por baixo
    void CriarPortal(float z)
    {
        // usa o chão mais alto das 3 faixas (se o terreno for torto, ninguém fica sem espaço)
        float chao = float.MinValue;
        for (int f = 0; f < 3; f++)
            for (float dz = -0.5f; dz <= 0.5f; dz += 0.5f)
                chao = Mathf.Max(chao, AlturaDoChao(XDaFaixa(f), z + dz));

        float largura = LarguraDaFaixa * 3f + 1f;
        float baixoDaPlaca = AlturaDaPassagem();   // entre "lula rolando" e "lula em pé"
        float alturaTotal = baixoDaPlaca + 3.5f;

        GameObject portal = new GameObject("Portal_Rolar");
        portal.transform.SetParent(grupo, false);
        portal.transform.position = new Vector3(CentroX, chao, z);

        CriarMaterias();

        // dois postes de bengala
        for (int lado = -1; lado <= 1; lado += 2)
        {
            GameObject poste = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            poste.name = "Poste";
            poste.transform.SetParent(portal.transform, false);
            poste.transform.localPosition = new Vector3(lado * (largura / 2f + 0.3f), alturaTotal / 2f, 0f);
            poste.transform.localScale = new Vector3(0.6f, alturaTotal / 2f, 0.6f);
            poste.GetComponent<Renderer>().sharedMaterial = matBengala;
        }

        // a placa (wafer)
        GameObject placa = GameObject.CreatePrimitive(PrimitiveType.Cube);
        placa.name = "Placa";
        placa.transform.SetParent(portal.transform, false);
        float alturaDaPlaca = alturaTotal - baixoDaPlaca;
        placa.transform.localPosition = new Vector3(0f, baixoDaPlaca + alturaDaPlaca / 2f, 0f);
        placa.transform.localScale = new Vector3(largura, alturaDaPlaca, 0.6f);
        placa.GetComponent<Renderer>().sharedMaterial = matWafer;

        // faixinha de bengala embaixo da placa (deixa claro onde é a "altura")
        GameObject faixa = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        faixa.name = "Barra";
        Object.Destroy(faixa.GetComponent<Collider>());
        faixa.transform.SetParent(portal.transform, false);
        faixa.transform.localPosition = new Vector3(0f, baixoDaPlaca, -0.32f);
        faixa.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        faixa.transform.localScale = new Vector3(0.35f, largura / 2f, 0.35f);
        faixa.GetComponent<Renderer>().sharedMaterial = matBengala;

        portal.AddComponent<Obstaculo>();
        zonas.Add(new Zona { z = z, raio = 3f, tipo = "portal" });   // as faixas continuam "livres" (passa rolando)
    }

    // Mede a lula de verdade: altura em pé e altura rolando (a colisão vira uma bola
    // quando ela achata). A placa fica no meio das duas: em pé bate, rolando passa com folga.
    float AlturaDaPassagem()
    {
        CharacterController cc = corredor.GetComponent<CharacterController>();
        if (cc == null) return 1.65f;
        Vector3 e = corredor.transform.lossyScale;
        float emPe = cc.height * e.y;
        float raioRolando = cc.radius * Mathf.Max(e.x, e.z) * 1.1f;            // ela alarga 10% ao rolar
        float rolando = Mathf.Max(cc.height * e.y * corredor.alturaRolando, raioRolando * 2f) + cc.skinWidth * 2f;
        return (emPe + rolando) / 2f;
    }

    Molde MoldeSorteado(bool preferirGoma)
    {
        if (preferirGoma)
        {
            List<Molde> gomas = moldes.FindAll(m => m.ehGoma);
            if (gomas.Count > 0) return gomas[Random.Range(0, gomas.Count)];
        }
        return moldes[Random.Range(0, moldes.Count)];
    }

    public GameObject CriarCopia(Molde m, float x, float z, float escala)
    {
        if (m == null || m.objeto == null) return null;
        float chao = AlturaDoChao(x, z);

        GameObject o = Instantiate(m.objeto, grupo);   // o molde está desligado: a cópia nasce desligada
        o.name = m.objeto.name;
        o.transform.rotation = m.rotacao;
        o.transform.localScale = m.escala * escala;
        o.transform.position = new Vector3(x, chao, z) + m.deslocamento * escala;
        o.SetActive(true);
        return o;
    }

    // ------------------------------------------------------------------
    //  COLETÁVEIS
    // ------------------------------------------------------------------

    void SortearColetaveis(int quantos)
    {
        float zIni = corredor.transform.position.z + 25f;
        float zFim = ZChegada - 12f;
        float passo = (zFim - zIni) / quantos;
        int criados = 0;

        for (int i = 0; i < quantos; i++)
        {
            float zBase = zIni + passo * (i + 0.5f);
            bool ok = false;

            // tenta algumas vezes perto desse ponto
            for (int tentativa = 0; tentativa < 8 && !ok; tentativa++)
            {
                float z = zBase + Random.Range(-passo * 0.35f, passo * 0.35f);

                // às vezes em cima de um obstáculo (só pega pulando)
                if (Random.value < chanceEmCimaDoObstaculo)
                {
                    Zona perto = zonas.Find(zz => zz.tipo == "normal" && Mathf.Abs(zz.z - z) < passo * 0.4f);
                    if (perto != null)
                    {
                        int f = System.Array.IndexOf(perto.bloqueada, true);
                        // só em chão plano (na subida ou na descida o pulo fica traiçoeiro)
                        if (f >= 0 && perto.objetos[f] != null && Mathf.Abs(Subida(XDaFaixa(f), perto.z)) < 0.03f)
                        {
                            AbaixarObstaculo(perto.objetos[f], 1f);
                            Physics.SyncTransforms();
                            float topo;
                            if (TopoDoObstaculo(XDaFaixa(f), perto.z, out topo))
                            {
                                ok = CriarColetavel(new Vector3(XDaFaixa(f), topo - 0.1f, perto.z), true);
                                if (ok) continue;
                            }
                        }
                    }
                }

                List<int> faixas = new List<int> { 0, 1, 2 };
                Embaralhar(faixas);
                foreach (int f in faixas)
                {
                    if (!FaixaLivre(f, z, 4.5f)) continue;
                    ok = CriarColetavel(new Vector3(XDaFaixa(f), AlturaDoChao(XDaFaixa(f), z), z), false);
                    break;
                }
            }
            if (ok) criados++;
        }

        if (criados < quantos) Debug.Log("GeradorDaPista: criei " + criados + " de " + quantos + " coletáveis.");
    }

    public bool FaixaLivre(int faixa, float z, float folga)
    {
        foreach (Zona zz in zonas)
        {
            if (Mathf.Abs(zz.z - z) > zz.raio + folga) continue;
            if (zz.tipo == "anda" || zz.tipo == "portal" || zz.bloqueada[faixa]) return false;
        }
        return true;
    }

    // encolhe o obstáculo até a altura pedida, sem tirar o pé do chão
    static void AbaixarObstaculo(GameObject o, float altura)
    {
        Bounds b;
        if (!Limites(o, out b) || b.size.y <= altura) return;
        Vector3 pe = new Vector3(b.center.x, b.min.y, b.center.z);
        float fator = altura / b.size.y;
        o.transform.localScale *= fator;
        o.transform.position = pe + (o.transform.position - pe) * fator;
    }

    bool TopoDoObstaculo(float x, float z, out float topo)
    {
        Vector3 origem = new Vector3(x, 1000f, z);
        topo = float.MinValue;
        foreach (RaycastHit hit in Physics.RaycastAll(origem, Vector3.down, 3000f, ~0, QueryTriggerInteraction.Ignore))
            if (hit.collider.GetComponentInParent<Obstaculo>() != null && hit.point.y > topo) topo = hit.point.y;
        return topo > float.MinValue;
    }

    bool CriarColetavel(Vector3 chao, bool emCima)
    {
        GameObject suporte = new GameObject("Coletavel");
        suporte.transform.SetParent(grupo, false);
        suporte.transform.position = chao + Vector3.up * 0.8f;

        if (!ColocarModelo(suporte.transform, ModeloSorteado()))
        {
            Destroy(suporte);
            return false;
        }

        SushiColetavel c = suporte.AddComponent<SushiColetavel>();
        if (emCima) c.alturaParaPegar = 1.8f;   // passando por baixo não pega: tem que pular
        coletaveisCriados.Add(c);
        return true;
    }

    GameObject ModeloSorteado()
    {
        int conjunto = Personagens.Atual.conjuntoDeColetavel;
        conjuntoUsado = conjunto;
        if (coletaveis != null && conjunto < coletaveis.Length && coletaveis[conjunto] != null &&
            coletaveis[conjunto].modelos != null && coletaveis[conjunto].modelos.Length > 0)
        {
            GameObject[] lista = coletaveis[conjunto].modelos;
            GameObject m = lista[Random.Range(0, lista.Length)];
            if (m != null) return m;
        }
        // sem lista preenchida: usa os sushis que já estavam na cena
        return modelosDoFallback.Count > 0 ? modelosDoFallback[Random.Range(0, modelosDoFallback.Count)] : null;
    }

    static bool ColocarModelo(Transform suporte, GameObject modelo)
    {
        if (modelo == null) return false;
        GameObject obj = Instantiate(modelo, suporte);
        obj.SetActive(true);
        obj.transform.localRotation = modelo.transform.localRotation;
        obj.transform.position = suporte.position;
        foreach (Collider c in obj.GetComponentsInChildren<Collider>(true)) Destroy(c);
        foreach (MonoBehaviour mb in obj.GetComponentsInChildren<MonoBehaviour>(true)) Destroy(mb);

        Bounds b;
        if (!Limites(obj, out b)) return false;
        float fator = 1.45f / Mathf.Max(b.size.x, b.size.y, b.size.z, 0.01f);  // um pouco maior que antes, pra ver melhor
        obj.transform.localScale *= fator;
        if (Limites(obj, out b)) obj.transform.position += suporte.position - b.center;
        return true;
    }

    // Quando o jogador escolhe outro personagem no menu, os doces da pista mudam junto.
    public static void TrocarColetaveis()
    {
        GeradorDaPista g = Atual;
        if (g == null || g.conjuntoUsado == Personagens.Atual.conjuntoDeColetavel) return;

        foreach (SushiColetavel c in g.coletaveisCriados)
        {
            if (c == null) continue;
            for (int i = c.transform.childCount - 1; i >= 0; i--) Destroy(c.transform.GetChild(i).gameObject);
            ColocarModelo(c.transform, g.ModeloSorteado());
        }
    }

    // ------------------------------------------------------------------
    //  VISUAL DA PISTA
    // ------------------------------------------------------------------

    void DecorarPista()
    {
        CriarMaterias();
        float zIni = corredor.transform.position.z - 15f;
        float zFim = ZChegada + 30f;
        const float pedaco = 60f;   // junta tudo em blocos de 60 m (bem menos objetos pra desenhar)

        Mesh cilindro = MalhaDe(PrimitiveType.Cylinder);
        Mesh cubo = MalhaDe(PrimitiveType.Cube);

        for (float z0 = zIni; z0 < zFim; z0 += pedaco)
        {
            float z1 = Mathf.Min(z0 + pedaco, zFim);
            if (meioFioDeBengala)
            {
                List<CombineInstance> partes = new List<CombineInstance>();
                float borda = LarguraDaFaixa * 1.5f + 0.7f;
                for (int lado = -1; lado <= 1; lado += 2)
                    AdicionarSegmentos(partes, cilindro, CentroX + lado * borda, z0, z1, 6f, 0.45f, 0.22f, true);
                CriarBloco("MeioFio", partes, matBengala);
            }
            if (marcarFaixas)
            {
                List<CombineInstance> partes = new List<CombineInstance>();
                for (int lado = -1; lado <= 1; lado += 2)
                    AdicionarSegmentos(partes, cubo, CentroX + lado * LarguraDaFaixa / 2f, z0, z1, 5f, 0.14f, 0.03f, false);
                CriarBloco("Faixas", partes, matFaixa);
            }
        }
    }

    // pedaços que acompanham o chão (sobe e desce junto com o terreno)
    void AdicionarSegmentos(List<CombineInstance> partes, Mesh malha, float x, float z0, float z1,
                            float comprimento, float grossura, float alturaAcimaDoChao, bool ehCilindro)
    {
        for (float z = z0; z < z1; z += comprimento)
        {
            float tamanho = ehCilindro ? comprimento : comprimento * 0.45f;   // as faixas são tracejadas
            float y0 = AlturaDoChao(x, z), y1 = AlturaDoChao(x, z + tamanho);
            Vector3 a = new Vector3(x, y0 + alturaAcimaDoChao, z);
            Vector3 b = new Vector3(x, y1 + alturaAcimaDoChao, z + tamanho);
            Vector3 meio = (a + b) / 2f;
            Quaternion giro = Quaternion.LookRotation(b - a);
            Vector3 escala;
            if (ehCilindro)
            {
                giro *= Quaternion.Euler(90f, 0f, 0f);                 // o cilindro "deita" ao longo da pista
                escala = new Vector3(grossura, Vector3.Distance(a, b) / 2f, grossura);
            }
            else
            {
                escala = new Vector3(grossura, 0.04f, Vector3.Distance(a, b));
            }
            partes.Add(new CombineInstance { mesh = malha, transform = Matrix4x4.TRS(meio, giro, escala) });
        }
    }

    void CriarBloco(string nome, List<CombineInstance> partes, Material mat)
    {
        if (partes.Count == 0) return;
        Mesh m = new Mesh { name = nome };
        m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.CombineMeshes(partes.ToArray(), true, true);

        GameObject go = new GameObject(nome);
        go.transform.SetParent(grupo, false);
        go.AddComponent<MeshFilter>().sharedMesh = m;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // some quando fica bem pequenininho na tela
        LODGroup lod = go.AddComponent<LODGroup>();
        lod.SetLODs(new[] { new LOD(0.01f, new Renderer[] { mr }) });
        lod.RecalculateBounds();
    }

    static Mesh MalhaDe(PrimitiveType tipo)
    {
        GameObject g = GameObject.CreatePrimitive(tipo);
        Mesh m = g.GetComponent<MeshFilter>().sharedMesh;
        Destroy(g);
        return m;
    }

    // ------------------------------------------------------------------
    //  MATERIAIS (feitos por código, sem arquivo)
    // ------------------------------------------------------------------

    void CriarMaterias()
    {
        if (matBengala != null) return;

        // bengala: listras diagonais vermelho e branco
        Texture2D listras = new Texture2D(64, 64, TextureFormat.RGBA32, true);
        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
                listras.SetPixel(x, y, ((x + y) / 16) % 2 == 0 ? new Color(0.92f, 0.12f, 0.2f) : new Color(1f, 0.97f, 0.95f));
        listras.Apply();
        listras.wrapMode = TextureWrapMode.Repeat;
        matBengala = NovoMaterial(listras, new Vector2(1f, 4f));

        // wafer: chocolate claro com quadradinhos
        Texture2D wafer = new Texture2D(64, 64, TextureFormat.RGBA32, true);
        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                bool linha = x % 16 < 3 || y % 16 < 3;
                wafer.SetPixel(x, y, linha ? new Color(0.55f, 0.33f, 0.16f) : new Color(0.85f, 0.6f, 0.35f));
            }
        wafer.Apply();
        wafer.wrapMode = TextureWrapMode.Repeat;
        matWafer = NovoMaterial(wafer, new Vector2(4f, 2f));

        // faixas: rosa chiclete
        matFaixa = NovoMaterial(Texture2D.whiteTexture, Vector2.one);
        matFaixa.color = new Color(1f, 0.55f, 0.8f);
        if (matFaixa.HasProperty("_BaseColor")) matFaixa.SetColor("_BaseColor", new Color(1f, 0.55f, 0.8f));
    }

    static Material NovoMaterial(Texture tex, Vector2 repeticao)
    {
        Shader s = Shader.Find("Universal Render Pipeline/Lit");
        if (s == null) s = Shader.Find("Standard");
        Material m = new Material(s);
        m.mainTexture = tex;
        m.mainTextureScale = repeticao;
        if (m.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", tex); m.SetTextureScale("_BaseMap", repeticao); }
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.35f);
        m.enableInstancing = true;
        return m;
    }

    // ------------------------------------------------------------------
    //  AJUDANTES
    // ------------------------------------------------------------------

    // altura do chão (terreno ou rampas), ignorando obstáculos, coletáveis e o jogador
    public float AlturaDoChao(float x, float z)
    {
        // altura do terreno nesse ponto (se tiver terreno embaixo)
        float terreno = float.MinValue;
        foreach (Terrain t in Terrain.activeTerrains)
        {
            Vector3 inicio = t.transform.position, tam = t.terrainData.size;
            if (x >= inicio.x && x <= inicio.x + tam.x && z >= inicio.z && z <= inicio.z + tam.z)
                terreno = Mathf.Max(terreno, t.SampleHeight(new Vector3(x, 0f, z)) + inicio.y);
        }

        // colisores (terreno, rampas...), ignorando obstáculos, o jogador, nuvens
        // e qualquer coisa muito acima do terreno (enfeites no céu)
        Vector3 origem = new Vector3(x, 1000f, z);
        float melhor = float.MinValue;
        foreach (RaycastHit hit in Physics.RaycastAll(origem, Vector3.down, 3000f, ~0, QueryTriggerInteraction.Ignore))
        {
            Collider c = hit.collider;
            if (c.GetComponentInParent<Obstaculo>() != null) continue;
            if (c.GetComponentInParent<CharacterController>() != null) continue;
            if (c.GetComponentInParent<NuvemFlutuante>() != null) continue;
            if (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic) continue;
            if (terreno > float.MinValue && hit.point.y > terreno + 12f) continue;
            if (hit.point.y > melhor) melhor = hit.point.y;
        }
        if (melhor > float.MinValue) return melhor;
        if (terreno > float.MinValue) return terreno;
        return corredor != null ? corredor.transform.position.y : 0f;
    }

    public static bool Limites(GameObject go, out Bounds b)
    {
        b = new Bounds();
        bool achou = false;
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (r.name == "LOD_Imagem") continue;   // a "foto" do LOD não conta
            if (!achou) { b = r.bounds; achou = true; }
            else b.Encapsulate(r.bounds);
        }
        return achou;
    }

    static void Embaralhar<T>(List<T> lista)
    {
        for (int i = lista.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            T t = lista[i]; lista[i] = lista[j]; lista[j] = t;
        }
    }
}
