using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

// Menu "Candy Rush > 5 - Achar assets sem uso".
// Procura arquivos dentro de Assets que o jogo NÃO usa e deixa você
// mover para uma pasta separada (Assets/_SemUso) ou mandar para a Lixeira.
//
// Como ele decide o que é "usado":
//  1) tudo que as cenas do Build Settings usam (e o que esses arquivos usam, e assim por diante)
//  2) tudo que está em pastas "Resources" (o jogo carrega por nome, com Resources.Load)
//  3) tudo que as configurações do projeto usam (pipeline URP, ícone, Input System...)
//  4) todo caminho "Assets/..." escrito dentro dos scripts (ex.: as Ferramentas do menu Candy Rush)
// Scripts, pastas Editor/Plugins e arquivos de licença/créditos nunca entram na lista.
public class LimparProjeto : EditorWindow
{
    const string PASTA_SEM_USO = "Assets/_SemUso";

    static readonly string[] extensoesProtegidas =
    {
        ".cs", ".js", ".dll", ".asmdef", ".asmref", ".rsp", ".inputactions",
        ".so", ".a", ".aar", ".jar", ".bundle", ".jslib", ".jspre", ".mdb", ".pdb"
    };

    static readonly string[] pastasProtegidas =
    {
        "/Editor/", "/Editor Default Resources/", "/Gizmos/", "/Plugins/", "/StreamingAssets/", "/Resources/"
    };

    class Item
    {
        public string caminho;
        public long tamanho;
        public bool marcado;
    }

    class Grupo
    {
        public string nome;
        public List<Item> itens = new List<Item>();
        public long tamanho;
        public bool aberto;
    }

    List<Grupo> grupos = new List<Grupo>();
    long tamanhoTotalAssets;
    int totalUsados;
    string filtro = "";
    Vector2 rolagem;
    bool procurou;

    [MenuItem("Candy Rush/5 - Achar assets sem uso")]
    static void Abrir()
    {
        LimparProjeto janela = GetWindow<LimparProjeto>("Limpar Projeto");
        janela.minSize = new Vector2(520, 400);
        janela.Procurar();
    }

    // ------------------------------------------------------------------
    //  PROCURA
    // ------------------------------------------------------------------

    void Procurar()
    {
        try
        {
            EditorUtility.DisplayProgressBar("Limpar Projeto", "Vendo o que o jogo usa...", 0.1f);
            AssetDatabase.SaveAssets();

            string[] todos = AssetDatabase.GetAllAssetPaths()
                .Where(p => p.StartsWith("Assets/") && !AssetDatabase.IsValidFolder(p))
                .ToArray();

            HashSet<string> usados = new HashSet<string>(AcharRaizes(todos));

            EditorUtility.DisplayProgressBar("Limpar Projeto", "Seguindo as dependências...", 0.4f);
            foreach (string d in AssetDatabase.GetDependencies(usados.ToArray(), true))
                usados.Add(d);
            totalUsados = usados.Count;

            EditorUtility.DisplayProgressBar("Limpar Projeto", "Montando a lista...", 0.8f);
            Dictionary<string, Grupo> porPasta = new Dictionary<string, Grupo>();
            tamanhoTotalAssets = 0;

            foreach (string caminho in todos)
            {
                long tamanho = Tamanho(caminho);
                tamanhoTotalAssets += tamanho;

                if (usados.Contains(caminho) || Protegido(caminho)) continue;

                string nomeGrupo = NomeDoGrupo(caminho);
                Grupo g;
                if (!porPasta.TryGetValue(nomeGrupo, out g))
                {
                    g = new Grupo { nome = nomeGrupo };
                    porPasta[nomeGrupo] = g;
                }
                g.itens.Add(new Item { caminho = caminho, tamanho = tamanho });
                g.tamanho += tamanho;
            }

            grupos = porPasta.Values.OrderByDescending(g => g.tamanho).ToList();
            foreach (Grupo g in grupos) g.itens = g.itens.OrderByDescending(i => i.tamanho).ToList();
            procurou = true;
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
    }

    // As "raízes": o que com certeza o jogo usa. Tudo que elas usam também conta.
    static List<string> AcharRaizes(string[] todos)
    {
        List<string> raizes = new List<string>();

        // 1) cenas ligadas no Build Settings
        foreach (EditorBuildSettingsScene cena in EditorBuildSettings.scenes)
            if (cena.enabled && File.Exists(cena.path)) raizes.Add(cena.path);

        // 2) pastas Resources (o jogo carrega por nome em tempo de execução)
        raizes.AddRange(todos.Where(p => p.Contains("/Resources/")));

        // 3) o que as configurações do projeto usam (ProjectSettings/*.asset são texto com "guid: ...")
        Regex guidRegex = new Regex(@"guid: ([0-9a-f]{32})");
        if (Directory.Exists("ProjectSettings"))
        {
            foreach (string arquivo in Directory.GetFiles("ProjectSettings", "*.asset"))
            {
                string texto;
                try { texto = File.ReadAllText(arquivo); } catch { continue; }
                foreach (Match m in guidRegex.Matches(texto))
                {
                    string p = AssetDatabase.GUIDToAssetPath(m.Groups[1].Value);
                    if (!string.IsNullOrEmpty(p) && p.StartsWith("Assets/")) raizes.Add(p);
                }
            }
        }

        // 4) caminhos "Assets/..." escritos nos scripts (arquivo ou pasta inteira)
        Regex textoRegex = new Regex("\"(Assets/[^\"]+)\"");
        foreach (string script in todos.Where(p => p.EndsWith(".cs")))
        {
            string codigo;
            try { codigo = File.ReadAllText(script); } catch { continue; }
            foreach (Match m in textoRegex.Matches(codigo))
            {
                string citado = m.Groups[1].Value.TrimEnd('/');
                if (citado == "Assets") continue;
                if (AssetDatabase.IsValidFolder(citado))
                    raizes.AddRange(todos.Where(p => p.StartsWith(citado + "/")));
                else if (File.Exists(citado))
                    raizes.Add(citado);
            }
        }

        return raizes;
    }

    static bool Protegido(string caminho)
    {
        string ext = Path.GetExtension(caminho).ToLowerInvariant();
        if (extensoesProtegidas.Contains(ext)) return true;

        string comBarra = "/" + caminho;
        foreach (string pasta in pastasProtegidas)
            if (comBarra.Contains(pasta)) return true;

        // licenças e créditos: os autores dos pacotes pedem pra manter
        string nome = Path.GetFileName(caminho).ToLowerInvariant();
        if (nome.Contains("licen") || nome.Contains("credit") || nome.Contains("credito")) return true;

        return false;
    }

    // "Assets/Styloo/3D Food Asset Pack/x.fbx" -> "Styloo"
    static string NomeDoGrupo(string caminho)
    {
        string[] partes = caminho.Split('/');
        return partes.Length > 2 ? partes[1] : "(soltos em Assets)";
    }

    static long Tamanho(string caminho)
    {
        try { return new FileInfo(caminho).Length; } catch { return 0; }
    }

    // ------------------------------------------------------------------
    //  JANELA
    // ------------------------------------------------------------------

    void OnGUI()
    {
        EditorGUILayout.Space(4);
        EditorGUILayout.HelpBox(
            "Arquivos que nenhuma cena do Build Settings usa (nem pastas Resources, configurações do projeto " +
            "ou caminhos escritos nos scripts). Scripts e licenças nunca aparecem aqui.\n" +
            "Dica: faça um commit no git antes de apagar. Se tiver dúvida, use \"Mover para _SemUso\" e teste o jogo.",
            MessageType.Info);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Procurar de novo", GUILayout.Width(130))) Procurar();
            GUILayout.FlexibleSpace();
            filtro = EditorGUILayout.TextField(filtro, EditorStyles.toolbarSearchField, GUILayout.Width(220));
        }

        if (!procurou) return;

        int qtdSemUso = grupos.Sum(g => g.itens.Count);
        long tamSemUso = grupos.Sum(g => g.tamanho);
        int qtdMarcados = grupos.Sum(g => g.itens.Count(i => i.marcado));
        long tamMarcados = grupos.Sum(g => g.itens.Where(i => i.marcado).Sum(i => i.tamanho));

        EditorGUILayout.Space(2);
        EditorGUILayout.LabelField(
            qtdSemUso + " arquivos sem uso  •  " + EditorUtility.FormatBytes(tamSemUso) +
            "  (de " + EditorUtility.FormatBytes(tamanhoTotalAssets) + " em Assets)  •  " + totalUsados + " usados",
            EditorStyles.boldLabel);

        if (qtdSemUso == 0)
        {
            EditorGUILayout.HelpBox("Nada sobrando. Projeto limpinho!", MessageType.None);
            return;
        }

        rolagem = EditorGUILayout.BeginScrollView(rolagem);
        string f = filtro.ToLowerInvariant();
        foreach (Grupo g in grupos)
        {
            List<Item> visiveis = string.IsNullOrEmpty(f)
                ? g.itens
                : g.itens.Where(i => i.caminho.ToLowerInvariant().Contains(f)).ToList();
            if (visiveis.Count == 0) continue;

            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                bool todosMarcados = visiveis.All(i => i.marcado);
                bool novo = EditorGUILayout.Toggle(todosMarcados, GUILayout.Width(16));
                if (novo != todosMarcados) foreach (Item i in visiveis) i.marcado = novo;

                g.aberto = EditorGUILayout.Foldout(g.aberto || !string.IsNullOrEmpty(f),
                    g.nome + "   (" + visiveis.Count + " arquivos, " + EditorUtility.FormatBytes(visiveis.Sum(i => i.tamanho)) + ")",
                    true);
            }

            if (!g.aberto && string.IsNullOrEmpty(f)) continue;

            foreach (Item item in visiveis)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Space(22);
                    item.marcado = EditorGUILayout.Toggle(item.marcado, GUILayout.Width(16));
                    GUILayout.Label(AssetDatabase.GetCachedIcon(item.caminho), GUILayout.Width(18), GUILayout.Height(18));
                    if (GUILayout.Button(item.caminho.Substring("Assets/".Length), EditorStyles.label))
                        EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<Object>(item.caminho));
                    GUILayout.FlexibleSpace();
                    GUILayout.Label(EditorUtility.FormatBytes(item.tamanho), GUILayout.Width(70));
                }
            }
        }
        EditorGUILayout.EndScrollView();

        EditorGUILayout.Space(4);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Marcar todos")) Marcar(true);
            if (GUILayout.Button("Desmarcar todos")) Marcar(false);
        }

        EditorGUILayout.LabelField(qtdMarcados + " marcados  •  " + EditorUtility.FormatBytes(tamMarcados));

        using (new EditorGUI.DisabledScope(qtdMarcados == 0))
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Mover para _SemUso", GUILayout.Height(28))) MoverMarcados();
            GUI.backgroundColor = new Color(1f, 0.6f, 0.6f);
            if (GUILayout.Button("Mandar para a Lixeira", GUILayout.Height(28))) ApagarMarcados();
            GUI.backgroundColor = Color.white;
        }
        EditorGUILayout.Space(4);
    }

    void Marcar(bool valor)
    {
        string f = filtro.ToLowerInvariant();
        foreach (Grupo g in grupos)
            foreach (Item i in g.itens)
                if (string.IsNullOrEmpty(f) || i.caminho.ToLowerInvariant().Contains(f))
                    i.marcado = valor;
    }

    List<string> Marcados()
    {
        return grupos.SelectMany(g => g.itens).Where(i => i.marcado).Select(i => i.caminho).ToList();
    }

    // ------------------------------------------------------------------
    //  AÇÕES
    // ------------------------------------------------------------------

    // Move mantendo as pastas: Assets/Styloo/x.fbx -> Assets/_SemUso/Styloo/x.fbx
    // (o .meta vai junto, então dá pra devolver sem quebrar nada)
    void MoverMarcados()
    {
        List<string> lista = Marcados().Where(p => !p.StartsWith(PASTA_SEM_USO + "/")).ToList();
        if (lista.Count == 0) return;

        if (!EditorUtility.DisplayDialog("Mover para _SemUso",
                "Mover " + lista.Count + " arquivos para " + PASTA_SEM_USO + "?\n\n" +
                "Depois teste o jogo. Se estiver tudo certo, você pode mandar essa pasta para a Lixeira.",
                "Mover", "Cancelar"))
            return;

        // primeiro cria todas as pastas de destino (fora do "modo lote" da Unity)
        foreach (string origem in lista)
            CriarPastas(Path.GetDirectoryName(Destino(origem)).Replace('\\', '/'));

        List<string> erros = new List<string>();
        try
        {
            AssetDatabase.StartAssetEditing();   // move tudo de uma vez, bem mais rápido
            for (int n = 0; n < lista.Count; n++)
            {
                string origem = lista[n];
                EditorUtility.DisplayProgressBar("Movendo", origem, (float)n / lista.Count);
                string erro = AssetDatabase.MoveAsset(origem, Destino(origem));
                if (!string.IsNullOrEmpty(erro)) erros.Add(origem + ": " + erro);
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
            EditorUtility.ClearProgressBar();
            AssetDatabase.Refresh();
        }

        if (erros.Count > 0) Debug.LogWarning("Limpar Projeto: não deu pra mover:\n" + string.Join("\n", erros));
        Debug.Log("Limpar Projeto: " + (lista.Count - erros.Count) + " arquivos movidos para " + PASTA_SEM_USO);
        Procurar();
    }

    void ApagarMarcados()
    {
        List<string> lista = Marcados();
        if (lista.Count == 0) return;
        long tamanho = grupos.SelectMany(g => g.itens).Where(i => i.marcado).Sum(i => i.tamanho);

        if (!EditorUtility.DisplayDialog("Mandar para a Lixeira",
                "Mandar " + lista.Count + " arquivos (" + EditorUtility.FormatBytes(tamanho) + ") para a Lixeira do Windows?\n\n" +
                "Dá pra recuperar pela Lixeira ou pelo git, mas faça um commit antes por garantia.",
                "Mandar para a Lixeira", "Cancelar"))
            return;

        List<string> falhas = new List<string>();
        AssetDatabase.MoveAssetsToTrash(lista.ToArray(), falhas);
        AssetDatabase.Refresh();

        if (falhas.Count > 0) Debug.LogWarning("Limpar Projeto: não deu pra apagar:\n" + string.Join("\n", falhas));
        Debug.Log("Limpar Projeto: " + (lista.Count - falhas.Count) + " arquivos mandados para a Lixeira.");
        Procurar();
    }

    static string Destino(string origem)
    {
        return PASTA_SEM_USO + "/" + origem.Substring("Assets/".Length);
    }

    // cria Assets/_SemUso/A/B/C, uma pasta de cada vez
    static void CriarPastas(string caminho)
    {
        if (AssetDatabase.IsValidFolder(caminho)) return;
        string pai = Path.GetDirectoryName(caminho).Replace('\\', '/');
        CriarPastas(pai);
        AssetDatabase.CreateFolder(pai, Path.GetFileName(caminho));
    }
}
