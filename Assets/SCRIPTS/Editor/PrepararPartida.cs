using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Menu "Candy Rush > 8 - Preparar partida aleatoria".
// Cria (ou atualiza) o objeto GERADOR_DA_PISTA na cena, com:
//   - GeradorDaPista: sorteia obstáculos e coletáveis a cada partida
//   - ChuvaDeDoces: doces caindo do céu
// e preenche os doces que cada lula coleta.
public static class PrepararPartida
{
    const string PREFABS = "Assets/IMPORT/Styloo/3D Food Asset Pack/Prefabs/";
    const string ITENS = "Assets/IMPORT/RECURSOS/ITEMS/";

    // a ordem tem que bater com Personagens.Todos (conjuntoDeColetavel)
    static readonly string[] nomes = { "Sushis (Lula Uva)", "Balas (Lula Morango)", "Cookies (Lula Menta)", "Donuts (Lula Mirtilo)" };
    static readonly string[][] caminhos =
    {
        new[] { PREFABS + "SushisMaguro.prefab", PREFABS + "SushisSalmon.prefab", PREFABS + "SushisEggSingle.prefab",
                PREFABS + "SushisRoundMaguro.prefab", PREFABS + "SushisRoundsalmon.prefab", PREFABS + "SushisRoundEgg.prefab" },
        new[] { PREFABS + "candypillchoco.prefab", PREFABS + "candypillgreen.prefab",
                PREFABS + "candypillred.prefab", PREFABS + "candypillyellow.prefab" },
        new[] { PREFABS + "cookie.prefab", PREFABS + "cookiecolorful.prefab",
                PREFABS + "cookiecolorful_001.prefab", PREFABS + "cookiehalf.prefab" },
        new[] { ITENS + "Donut by Poly by Google - 7_-6fUJOawi.glb", ITENS + "Donut by jeremy - 6LSB0OZK8I7.glb" },
    };

    [MenuItem("Candy Rush/8 - Preparar partida aleatoria")]
    static void Preparar()
    {
        GeradorDaPista gerador = Object.FindFirstObjectByType<GeradorDaPista>();
        if (gerador == null)
        {
            GameObject go = new GameObject("GERADOR_DA_PISTA");
            Undo.RegisterCreatedObjectUndo(go, "Preparar partida");
            gerador = go.AddComponent<GeradorDaPista>();
        }
        if (gerador.GetComponent<ChuvaDeDoces>() == null) Undo.AddComponent<ChuvaDeDoces>(gerador.gameObject);

        Undo.RecordObject(gerador, "Preparar partida");
        List<string> faltando = new List<string>();
        gerador.coletaveis = new GeradorDaPista.ConjuntoDeColetaveis[caminhos.Length];
        for (int i = 0; i < caminhos.Length; i++)
        {
            List<GameObject> modelos = new List<GameObject>();
            foreach (string c in caminhos[i])
            {
                GameObject m = AssetDatabase.LoadAssetAtPath<GameObject>(c);
                if (m != null) modelos.Add(m);
                else faltando.Add(c);
            }
            gerador.coletaveis[i] = new GeradorDaPista.ConjuntoDeColetaveis { nome = nomes[i], modelos = modelos.ToArray() };
        }

        EditorUtility.SetDirty(gerador);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Selection.activeGameObject = gerador.gameObject;

        string msg = "Pronto! O objeto GERADOR_DA_PISTA está na cena.\n\n" +
                     "A cada partida: obstáculos e doces sorteados, portal de rolar, fileira de pular, " +
                     "doce que anda, chuva de doces e velocidade subindo.\n\n" +
                     "Os obstáculos e sushis que já estão na cena viram 'moldes' (somem quando o jogo começa).\n\n" +
                     "Salve a cena (Ctrl+S) e aperte Play.";
        if (faltando.Count > 0)
            msg += "\n\nNão achei estes modelos (o personagem usa os sushis da cena no lugar):\n" + string.Join("\n", faltando);
        EditorUtility.DisplayDialog("Partida aleatória", msg, "Legal!");
    }
}
