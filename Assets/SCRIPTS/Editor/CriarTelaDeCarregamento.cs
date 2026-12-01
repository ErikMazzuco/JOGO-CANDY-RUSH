using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Menu "Candy Rush > 6 - Criar tela de carregamento".
// Cria a cena Assets/Scenes/Carregando.unity (só uma câmera + o script TelaDeCarregamento)
// e coloca ela em PRIMEIRO no Build Settings, antes da cena do jogo.
public static class CriarTelaDeCarregamento
{
    const string CAMINHO = "Assets/Scenes/Carregando.unity";

    [MenuItem("Candy Rush/6 - Criar tela de carregamento")]
    static void Criar()
    {
        // pergunta se quer salvar a cena aberta antes de trocar
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string cenaAnterior = EditorSceneManager.GetActiveScene().path;

        // cena nova e vazia
        var cena = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        GameObject cam = new GameObject("Main Camera");
        cam.tag = "MainCamera";
        Camera c = cam.AddComponent<Camera>();
        c.clearFlags = CameraClearFlags.SolidColor;
        c.backgroundColor = new Color(0.85f, 0.35f, 0.6f);

        new GameObject("TelaDeCarregamento").AddComponent<TelaDeCarregamento>();

        if (!AssetDatabase.IsValidFolder("Assets/Scenes")) AssetDatabase.CreateFolder("Assets", "Scenes");
        EditorSceneManager.SaveScene(cena, CAMINHO);

        // Build Settings: Carregando primeiro, depois as outras (sem repetir)
        List<EditorBuildSettingsScene> lista = new List<EditorBuildSettingsScene>();
        lista.Add(new EditorBuildSettingsScene(CAMINHO, true));
        foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
            if (s.path != CAMINHO) lista.Add(s);
        EditorBuildSettings.scenes = lista.ToArray();

        // volta pra cena que estava aberta
        if (!string.IsNullOrEmpty(cenaAnterior)) EditorSceneManager.OpenScene(cenaAnterior);

        EditorUtility.DisplayDialog("Tela de carregamento",
            "Pronto! A cena \"Carregando\" foi criada e é a primeira do Build Settings.\n\n" +
            "Para ver funcionando: abra a cena Assets/Scenes/Carregando e aperte Play " +
            "(ou faça o build do jogo).", "Legal!");
    }
}
