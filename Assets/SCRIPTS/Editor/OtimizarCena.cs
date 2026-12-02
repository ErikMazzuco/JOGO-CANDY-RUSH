using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Menu "Candy Rush > 7 - Otimizar a cena (LOD com imagens)".
//
// LOD com IMAGEM (impostor):
//   Para cada doce/enfeite da cena, a ferramenta tira uma "foto" dele de frente
//   (do jeito que o jogador vê, olhando pra frente na pista) e salva como PNG.
//   Depois coloca um LOD Group no objeto:
//     - perto: o modelo 3D normal
//     - longe: um quadrado com a foto (2 triângulos em vez de milhares)
//     - bem longe: some
//   Objetos iguais (mesmo prefab e mesma rotação) usam a MESMA foto e o mesmo material.
//
// Ajustes rápidos (opcionais):
//   - tira a sombra das luzes pequenas (point/spot): sombra de point light renderiza a cena 6x
//   - limita a distância das árvores e da grama dos terrenos
//
// Tudo tem Ctrl+Z, e o botão "Remover LODs" desfaz os LODs de uma vez.
public class OtimizarCena : EditorWindow
{
    const string PASTA = "Assets/LOD_Imagens";
    const string NOME_IMAGEM = "LOD_Imagem";
    const int CAMADA_FOTO = 31;   // camada usada só na hora de tirar as fotos

    // % da altura da tela
    float trocarPorImagem = 5f;     // menor que isso: vira imagem
    float sumir = 0.5f;             // menor que isso: some
    int resolucao = 128;
    float tamanhoMaximo = 25f;      // objetos maiores que isso (m) não viram foto

    bool tirarSombraDasLuzes = true;
    bool limitarTerreno = true;
    float distanciaArvores = 200f;
    float distanciaGrama = 100f;

    Vector2 rolagem;
    string relatorio = "";
    // lista de todos os objetos da cena e a situação de cada um (guardada: procurar toda hora é lento)
    class Situacao
    {
        public GameObject objeto;
        public bool temLOD;
        public string motivo;   // por que ficou de fora (null = pode ter LOD)
    }
    List<Situacao> situacoes;
    bool verComLOD, verDeFora;

    List<GameObject> alvos
    {
        get
        {
            if (situacoes == null) situacoes = Classificar(tamanhoMaximo);
            return situacoes.Where(x => !x.temLOD && x.motivo == null).Select(x => x.objeto).ToList();
        }
    }

    void OnEnable() { situacoes = null; }
    void OnHierarchyChange() { situacoes = null; Repaint(); }

    // scripts de coisas que se mexem/giram: não podem virar imagem
    static readonly string[] scriptsQueMexem =
    {
        "ColetavelAnimacao", "PirulitoCaindo", "SushiColetavel", "Coletavel", "RunnerController"
    };

    [MenuItem("Candy Rush/7 - Otimizar a cena (LOD com imagens)")]
    static void Abrir()
    {
        OtimizarCena j = GetWindow<OtimizarCena>("Otimizar Cena");
        j.minSize = new Vector2(420, 460);
    }

    // ------------------------------------------------------------------
    //  JANELA
    // ------------------------------------------------------------------

    void OnGUI()
    {
        rolagem = EditorGUILayout.BeginScrollView(rolagem);

        EditorGUILayout.LabelField("LOD com imagem", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "De longe, cada doce vira uma foto dele mesmo (um quadradinho), e bem longe ele some.\n" +
            "Sushis, pirulitos que caem e o jogador ficam de fora (eles giram).", MessageType.Info);

        List<GameObject> prontos = alvos;
        int comLOD = situacoes.Count(x => x.temLOD);
        int deFora = situacoes.Count(x => !x.temLOD && x.motivo != null);
        EditorGUILayout.LabelField("Já têm LOD: " + comLOD + "   |   vão ganhar agora: " + prontos.Count +
                                   "   |   ficam de fora: " + deFora, EditorStyles.miniBoldLabel);

        trocarPorImagem = EditorGUILayout.Slider(new GUIContent("Virar imagem abaixo de (% da tela)",
            "Quando o objeto ocupar menos que isso da altura da tela, troca pela foto."), trocarPorImagem, 1f, 30f);
        sumir = EditorGUILayout.Slider(new GUIContent("Sumir abaixo de (% da tela)",
            "Quando ficar menor que isso, o objeto nem é desenhado."), sumir, 0f, trocarPorImagem - 0.1f);
        resolucao = EditorGUILayout.IntPopup("Tamanho das fotos", resolucao,
            new[] { "64 px", "128 px", "256 px" }, new[] { 64, 128, 256 });
        float novoMax = EditorGUILayout.FloatField(new GUIContent("Ignorar maiores que (m)",
            "Objetos enormes (rampas, chegada) sempre aparecem grandes na tela: foto não ajuda."), tamanhoMaximo);
        if (!Mathf.Approximately(novoMax, tamanhoMaximo)) { tamanhoMaximo = novoMax; situacoes = null; }

        using (new EditorGUILayout.HorizontalScope())
        {
            GUI.backgroundColor = new Color(0.7f, 1f, 0.7f);
            if (GUILayout.Button("Criar LODs", GUILayout.Height(30))) { CriarLODs(prontos); situacoes = null; }
            GUI.backgroundColor = Color.white;
            if (GUILayout.Button("Remover LODs", GUILayout.Height(30))) { RemoverLODs(); situacoes = null; }
        }

        if (situacoes == null) situacoes = Classificar(tamanhoMaximo);
        DesenharLista();

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("Ajustes rápidos", EditorStyles.boldLabel);

        List<Light> luzes = LuzesPequenasComSombra();
        tirarSombraDasLuzes = EditorGUILayout.ToggleLeft(
            "Tirar a sombra das luzes pequenas (" + luzes.Count + " com sombra agora)", tirarSombraDasLuzes);
        limitarTerreno = EditorGUILayout.ToggleLeft("Limitar árvores e grama dos terrenos", limitarTerreno);
        using (new EditorGUI.DisabledScope(!limitarTerreno))
        {
            EditorGUI.indentLevel++;
            distanciaArvores = EditorGUILayout.FloatField("Árvores até (m)", distanciaArvores);
            distanciaGrama = EditorGUILayout.FloatField("Grama/detalhes até (m)", distanciaGrama);
            EditorGUI.indentLevel--;
        }
        if (GUILayout.Button("Aplicar ajustes", GUILayout.Height(26))) AplicarAjustes();

        if (!string.IsNullOrEmpty(relatorio))
        {
            EditorGUILayout.Space(6);
            EditorGUILayout.HelpBox(relatorio, MessageType.None);
        }

        EditorGUILayout.Space(6);
        EditorGUILayout.HelpBox("Depois, salve a cena (Ctrl+S). Tudo dá pra desfazer com Ctrl+Z.", MessageType.None);
        EditorGUILayout.EndScrollView();
    }

    void DesenharLista()
    {
        EditorGUILayout.Space(4);
        List<Situacao> com = situacoes.Where(x => x.temLOD).ToList();
        List<Situacao> fora = situacoes.Where(x => !x.temLOD && x.motivo != null).ToList();

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Selecionar os que têm LOD")) Selection.objects = com.Select(x => (Object)x.objeto).ToArray();
            if (GUILayout.Button("Selecionar os de fora")) Selection.objects = fora.Select(x => (Object)x.objeto).ToArray();
        }

        verComLOD = EditorGUILayout.Foldout(verComLOD, "Com LOD (" + com.Count + ")", true);
        if (verComLOD)
            foreach (Situacao x in com.OrderBy(x => Caminho(x.objeto.transform)))
                LinhaDaLista(x.objeto, null);

        verDeFora = EditorGUILayout.Foldout(verDeFora, "Ficaram de fora (" + fora.Count + ")", true);
        if (verDeFora)
            foreach (var grupo in fora.GroupBy(x => x.motivo).OrderByDescending(g => g.Count()))
            {
                EditorGUILayout.LabelField("   " + grupo.Key + " (" + grupo.Count() + ")", EditorStyles.miniBoldLabel);
                foreach (Situacao x in grupo.OrderBy(x => Caminho(x.objeto.transform)))
                    LinhaDaLista(x.objeto, grupo.Key);
            }
    }

    // clicar no nome seleciona o objeto na Hierarchy e mostra na cena
    static void LinhaDaLista(GameObject go, string motivo)
    {
        if (go == null) return;
        if (GUILayout.Button("      " + Caminho(go.transform), EditorStyles.label))
        {
            Selection.activeGameObject = go;
            EditorGUIUtility.PingObject(go);
            if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.FrameSelected();
        }
    }

    static string Caminho(Transform t)
    {
        string c = t.name;
        while (t.parent != null) { t = t.parent; c = t.name + "/" + c; }
        return c;
    }

    // ------------------------------------------------------------------
    //  QUEM GANHA LOD
    // ------------------------------------------------------------------

    // Separa a cena em "objetos" (um prefab, ou um modelo solto colocado à mão)
    // e diz a situação de cada um.
    static List<Situacao> Classificar(float tamanhoMaximo)
    {
        List<Situacao> lista = new List<Situacao>();
        HashSet<GameObject> vistos = new HashSet<GameObject>();
        cacheAgrupador.Clear();
        foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (r.name == NOME_IMAGEM) continue;
            GameObject raiz = RaizDe(r);
            if (raiz == null || !raiz.scene.IsValid() || !vistos.Add(raiz)) continue;

            bool temLOD = raiz.transform.Find(NOME_IMAGEM) != null && raiz.GetComponent<LODGroup>() != null;
            lista.Add(new Situacao
            {
                objeto = raiz,
                temLOD = temLOD,
                motivo = temLOD ? null : MotivoParaPular(raiz, tamanhoMaximo)
            });
        }
        return lista;
    }

    // Prefab: o prefab inteiro. Objeto solto: sobe na hierarquia até chegar numa
    // pasta/agrupador (um pai que guarda vários objetos, tipo "MAP" ou "MMS").
    static GameObject RaizDe(Renderer r)
    {
        GameObject prefab = PrefabUtility.GetOutermostPrefabInstanceRoot(r.gameObject);
        if (prefab != null) return prefab;

        Transform t = r.transform;
        while (t.parent != null && !EhAgrupador(t.parent)) t = t.parent;
        return t.gameObject;
    }

    static Dictionary<Transform, bool> cacheAgrupador = new Dictionary<Transform, bool>();

    static bool EhAgrupador(Transform pai)
    {
        bool r;
        if (!cacheAgrupador.TryGetValue(pai, out r)) cacheAgrupador[pai] = r = CalcularAgrupador(pai);
        return r;
    }

    static bool CalcularAgrupador(Transform pai)
    {
        if (pai.GetComponent<Renderer>() != null) return false;                       // faz parte do modelo
        if (pai.GetComponent<LODGroup>() != null) return false;                       // já é a raiz de um LOD
        if (PrefabUtility.GetOutermostPrefabInstanceRoot(pai.gameObject) != null) return true;
        int filhosComDesenho = 0;
        foreach (Transform filho in pai)
            if (filho.name != NOME_IMAGEM && filho.GetComponentInChildren<Renderer>(true) != null) filhosComDesenho++;
        return filhosComDesenho > 1 || pai.parent == null && filhosComDesenho == 0;
    }

    // null = pode ter LOD; senão, o motivo de ficar de fora
    static string MotivoParaPular(GameObject raiz, float tamanhoMaximo)
    {
        if (raiz.GetComponentInParent<LODGroup>(true) != null) return "já tem um LOD feito à mão";
        if (raiz.CompareTag("Player") || raiz.GetComponentInParent<CharacterController>(true) != null)
            return "é o jogador";
        if (raiz.GetComponentInChildren<Animator>(true) != null || raiz.GetComponentInChildren<SkinnedMeshRenderer>(true) != null)
            return "tem animação";
        if (raiz.GetComponentInChildren<ParticleSystem>(true) != null) return "tem partículas";
        if (raiz.GetComponentInChildren<Camera>(true) != null) return "tem câmera";
        if (raiz.GetComponentInChildren<Light>(true) != null) return "tem luz";

        foreach (MonoBehaviour m in raiz.GetComponentsInChildren<MonoBehaviour>(true))
            if (m != null && scriptsQueMexem.Contains(m.GetType().Name)) return "gira ou se mexe (" + m.GetType().Name + ")";
        foreach (MonoBehaviour m in raiz.GetComponentsInParent<MonoBehaviour>(true))
            if (m != null && scriptsQueMexem.Contains(m.GetType().Name)) return "gira ou se mexe (" + m.GetType().Name + ")";

        Bounds b = Limites(raiz.GetComponentsInChildren<MeshRenderer>(true));
        float maior = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
        if (maior > tamanhoMaximo) return "grande demais (" + Mathf.RoundToInt(maior) + " m)";
        if (maior < 0.001f) return "sem tamanho";

        return null;
    }

    // ------------------------------------------------------------------
    //  CRIAR LODs
    // ------------------------------------------------------------------

    class Foto
    {
        public Material material;
    }

    void CriarLODs(List<GameObject> alvos)
    {
        if (alvos.Count == 0) { relatorio = "Nada pra fazer."; return; }

        CriarPasta(PASTA);
        CriarPasta(PASTA + "/Fotos");
        CriarPasta(PASTA + "/Materiais");

        Dictionary<string, Foto> fotos = new Dictionary<string, Foto>();
        Mesh quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        int grupoUndo = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Criar LODs com imagem");

        bool neblinaAntes = RenderSettings.fog;
        RenderSettings.fog = false;   // a neblina não pode sair na foto

        try
        {
            for (int i = 0; i < alvos.Count; i++)
            {
                GameObject raiz = alvos[i];
                if (EditorUtility.DisplayCancelableProgressBar("Criando LODs", raiz.name, (float)i / alvos.Count)) break;

                MeshRenderer[] originais = raiz.GetComponentsInChildren<MeshRenderer>(true)
                    .Where(r => r.name != NOME_IMAGEM).ToArray();
                Bounds b = Limites(originais);
                if (b.size.sqrMagnitude < 0.0001f) continue;

                // mesma foto para o mesmo prefab na mesma rotação (arredondada)
                string chave = Chave(raiz);
                Foto foto;
                if (!fotos.TryGetValue(chave, out foto))
                {
                    foto = TirarFoto(raiz, chave);
                    if (foto == null) continue;
                    fotos[chave] = foto;
                }

                // quadrado com a foto, de frente pra câmera do jogo (que olha pra +Z)
                GameObject imagem = new GameObject(NOME_IMAGEM);
                Undo.RegisterCreatedObjectUndo(imagem, "LOD");
                imagem.transform.SetParent(raiz.transform, false);
                imagem.transform.position = b.center;
                imagem.transform.rotation = Quaternion.identity;
                float lado = Mathf.Max(b.size.x, b.size.y) * 1.05f;
                float escalaPai = Mathf.Max(0.0001f, raiz.transform.lossyScale.x);
                imagem.transform.localScale = new Vector3(lado, lado, 1f) / escalaPai;

                imagem.AddComponent<MeshFilter>().sharedMesh = quad;
                MeshRenderer mr = imagem.AddComponent<MeshRenderer>();
                mr.sharedMaterial = foto.material;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;

                // LOD Group: perto = 3D, longe = foto, muito longe = nada
                LODGroup lod = raiz.GetComponent<LODGroup>();
                if (lod == null) lod = Undo.AddComponent<LODGroup>(raiz);
                else Undo.RecordObject(lod, "LOD");
                lod.SetLODs(new[]
                {
                    new LOD(trocarPorImagem / 100f, originais),
                    new LOD(sumir / 100f, new Renderer[] { mr })
                });
                lod.fadeMode = LODFadeMode.None;
                lod.RecalculateBounds();
            }
        }
        finally
        {
            RenderSettings.fog = neblinaAntes;
            EditorUtility.ClearProgressBar();
            Undo.CollapseUndoOperations(grupoUndo);
        }

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        relatorio = "Pronto! " + alvos.Count + " objetos ganharam LOD, usando " + fotos.Count + " fotos.\n" +
                    "Veja a lista \"Com LOD\" abaixo. As fotos ficam em " + PASTA + ". Salve a cena (Ctrl+S).";
    }

    static Bounds Limites(Renderer[] rs)
    {
        Bounds b = new Bounds();
        bool primeiro = true;
        foreach (Renderer r in rs)
        {
            if (r == null || r.name == NOME_IMAGEM) continue;
            if (primeiro) { b = r.bounds; primeiro = false; }
            else b.Encapsulate(r.bounds);
        }
        return b;
    }

    static string Chave(GameObject raiz)
    {
        GameObject original = PrefabUtility.GetCorrespondingObjectFromOriginalSource(raiz);
        string caminho = original != null ? AssetDatabase.GetAssetPath(original) : "";
        string nome = Path.GetFileNameWithoutExtension(caminho);
        Vector3 e = raiz.transform.eulerAngles;
        string limpo = new string(nome.Where(c => char.IsLetterOrDigit(c) || c == '_' || c == '-').ToArray());
        if (limpo.Length > 40) limpo = limpo.Substring(0, 40);

        // os materiais entram no código: mesmo modelo com outra cor = outra foto
        string materiais = string.Join(",", raiz.GetComponentsInChildren<MeshRenderer>(true)
            .SelectMany(r => r.sharedMaterials).Where(m => m != null).Select(m => m.name));
        string malhas = string.Join(",", raiz.GetComponentsInChildren<MeshFilter>(true)
            .Where(f => f.sharedMesh != null && f.name != NOME_IMAGEM).Select(f => f.sharedMesh.name));
        if (string.IsNullOrEmpty(limpo))   // objeto solto (não é prefab): usa o nome da malha
            limpo = new string(malhas.Split(',')[0].Where(c => char.IsLetterOrDigit(c) || c == '_' || c == '-').Take(40).ToArray());
        materiais += "|" + malhas;
        return limpo + "_" + Arred(e.x) + "_" + Arred(e.y) + "_" + Arred(e.z) + "_" +
               CodigoEstavel(caminho + "|" + materiais);
    }

    // arredonda o ângulo para 0, 45, 90... (rotações parecidas usam a mesma foto)
    static int Arred(float angulo)
    {
        return Mathf.RoundToInt(Mathf.Repeat(angulo, 360f) / 45f) % 8 * 45;
    }

    // número curto que é sempre o mesmo para o mesmo texto (o GetHashCode pode mudar)
    static string CodigoEstavel(string texto)
    {
        uint h = 2166136261;
        foreach (char c in texto) { h ^= c; h *= 16777619; }
        return (h % 100000).ToString("00000");
    }

    // Tira a foto: copia o objeto pra longe, numa camada só dele, e fotografa com uma câmera ortográfica.
    Foto TirarFoto(GameObject modelo, string chave)
    {
        string caminhoPng = PASTA + "/Fotos/" + chave + ".png";
        string caminhoMat = PASTA + "/Materiais/" + chave + ".mat";

        if (!File.Exists(caminhoPng))
        {
            GameObject copia = Object.Instantiate(modelo);
            copia.hideFlags = HideFlags.HideAndDontSave;
            copia.transform.position = modelo.transform.position + new Vector3(0f, 2000f, 0f);
            copia.transform.rotation = modelo.transform.rotation;
            copia.transform.localScale = modelo.transform.lossyScale;
            foreach (Transform t in copia.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = CAMADA_FOTO;
            foreach (MonoBehaviour m in copia.GetComponentsInChildren<MonoBehaviour>(true)) m.enabled = false;

            Bounds b = Limites(copia.GetComponentsInChildren<Renderer>(true));
            float lado = Mathf.Max(b.size.x, b.size.y) * 1.05f;

            GameObject camObj = new GameObject("CameraDaFoto");
            camObj.hideFlags = HideFlags.HideAndDontSave;
            Camera cam = camObj.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = lado / 2f;
            cam.aspect = 1f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(1f, 0f, 1f, 0f);   // magenta: se a transparência falhar, recorta por cor
            cam.cullingMask = 1 << CAMADA_FOTO;
            cam.allowHDR = false;
            cam.allowMSAA = false;
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = b.size.z + 20f;
            camObj.transform.position = b.center - Vector3.forward * (b.size.z / 2f + 10f);
            camObj.transform.rotation = Quaternion.identity;   // olhando pra +Z, igual a câmera do jogo

            RenderTexture rt = RenderTexture.GetTemporary(resolucao, resolucao, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();

            RenderTexture antes = RenderTexture.active;
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(resolucao, resolucao, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, resolucao, resolucao), 0, 0);
            tex.Apply();
            RenderTexture.active = antes;

            cam.targetTexture = null;
            RenderTexture.ReleaseTemporary(rt);
            Object.DestroyImmediate(camObj);
            Object.DestroyImmediate(copia);

            Recortar(tex);
            EspalharCor(tex);
            File.WriteAllBytes(caminhoPng, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(caminhoPng);
            TextureImporter imp = (TextureImporter)AssetImporter.GetAtPath(caminhoPng);
            imp.textureType = TextureImporterType.Default;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = true;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.SaveAndReimport();
        }

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(caminhoMat);
        if (mat == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Transparent Cutout");
            if (shader == null) { Debug.LogWarning("Otimizar: não achei shader para as fotos."); return null; }

            mat = new Material(shader);
            Texture2D foto = AssetDatabase.LoadAssetAtPath<Texture2D>(caminhoPng);
            mat.mainTexture = foto;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", foto);
            if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 1f);
            if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", 0.5f);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            mat.enableInstancing = true;
            AssetDatabase.CreateAsset(mat, caminhoMat);
        }

        return new Foto { material = mat };
    }

    // Deixa o fundo totalmente transparente. Se a transparência da câmera falhou
    // (tudo veio opaco), recorta pelo magenta do fundo.
    static void Recortar(Texture2D tex)
    {
        Color32[] px = tex.GetPixels32();
        bool temTransparente = px.Any(c => c.a < 255);
        for (int i = 0; i < px.Length; i++)
        {
            Color32 c = px[i];
            bool fundo = temTransparente ? c.a < 8 : (c.r > 230 && c.g < 40 && c.b > 230);
            px[i] = fundo ? new Color32(0, 0, 0, 0) : new Color32(c.r, c.g, c.b, temTransparente ? c.a : (byte)255);
        }
        tex.SetPixels32(px);
        tex.Apply();
    }

    // Pinta os pixels transparentes com a cor do vizinho,
    // pra não aparecer uma borda preta em volta do recorte.
    static void EspalharCor(Texture2D tex)
    {
        int w = tex.width, h = tex.height;
        Color32[] px = tex.GetPixels32();
        for (int passada = 0; passada < 4; passada++)
        {
            Color32[] novo = (Color32[])px.Clone();
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (px[i].a > 0) continue;
                    int r = 0, g = 0, bl = 0, n = 0;
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int xx = x + dx, yy = y + dy;
                            if (xx < 0 || yy < 0 || xx >= w || yy >= h) continue;
                            Color32 c = px[yy * w + xx];
                            if (c.a == 0 && !(c.r > 0 || c.g > 0 || c.b > 0)) continue;
                            r += c.r; g += c.g; bl += c.b; n++;
                        }
                    if (n > 0) novo[i] = new Color32((byte)(r / n), (byte)(g / n), (byte)(bl / n), 0);
                }
            }
            px = novo;
        }
        tex.SetPixels32(px);
        tex.Apply();
    }

    // ------------------------------------------------------------------
    //  REMOVER LODs
    // ------------------------------------------------------------------

    void RemoverLODs()
    {
        int grupoUndo = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Remover LODs com imagem");
        int n = 0;

        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t == null || t.name != NOME_IMAGEM) continue;
            GameObject raiz = t.parent != null ? t.parent.gameObject : null;
            Undo.DestroyObjectImmediate(t.gameObject);
            if (raiz != null)
            {
                LODGroup lod = raiz.GetComponent<LODGroup>();
                if (lod != null) Undo.DestroyObjectImmediate(lod);
            }
            n++;
        }

        Undo.CollapseUndoOperations(grupoUndo);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        relatorio = n + " LODs removidos. (As fotos continuam em " + PASTA + "; pode apagar a pasta se quiser.)";
    }

    // ------------------------------------------------------------------
    //  AJUSTES RÁPIDOS
    // ------------------------------------------------------------------

    static List<Light> LuzesPequenasComSombra()
    {
        return Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(l => (l.type == LightType.Point || l.type == LightType.Spot) && l.shadows != LightShadows.None)
            .ToList();
    }

    void AplicarAjustes()
    {
        int luzes = 0, terrenos = 0;

        if (tirarSombraDasLuzes)
        {
            foreach (Light l in LuzesPequenasComSombra())
            {
                Undo.RecordObject(l, "Tirar sombra");
                l.shadows = LightShadows.None;
                luzes++;
            }
        }

        if (limitarTerreno)
        {
            foreach (Terrain t in Object.FindObjectsByType<Terrain>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Undo.RecordObject(t, "Limitar terreno");
                t.treeDistance = Mathf.Min(t.treeDistance, distanciaArvores);
                t.treeBillboardDistance = Mathf.Min(t.treeBillboardDistance, t.treeDistance);
                t.detailObjectDistance = Mathf.Min(t.detailObjectDistance, distanciaGrama);
                terrenos++;
            }
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        relatorio = "Ajustes aplicados: " + luzes + " luzes sem sombra, " + terrenos + " terrenos limitados. Salve a cena (Ctrl+S).";
    }

    static void CriarPasta(string caminho)
    {
        if (AssetDatabase.IsValidFolder(caminho)) return;
        string pai = Path.GetDirectoryName(caminho).Replace('\\', '/');
        CriarPasta(pai);
        AssetDatabase.CreateFolder(pai, Path.GetFileName(caminho));
    }
}
