
using UnityEngine;

// Mostra o FPS no canto da tela. Liga/desliga em Opções > MOSTRAR FPS.
public class FPSCounter : MonoBehaviour
{
    public float intervalo = 0.5f;

    private float tempo;
    private int frames;
    private float fps;
    private string texto = "FPS: 0";
    private GUIStyle estilo;   // criado uma vez só (antes era um novo a cada frame)

    void Update()
    {
        frames++;
        tempo += Time.unscaledDeltaTime;

        if (tempo >= intervalo)
        {
            fps = frames / tempo;
            frames = 0;
            tempo = 0;
            texto = "FPS: " + fps.ToString("F0");
        }
    }

    void OnGUI()
    {
        if (!Opcoes.MostrarFPS) return;

        if (estilo == null)
        {
            estilo = new GUIStyle();
            estilo.fontSize = 20;
            estilo.fontStyle = FontStyle.Bold;
            estilo.normal.textColor = Color.white;
        }

        // sombra preta + texto branco
        estilo.normal.textColor = Color.black;
        GUI.Label(new Rect(13, 13, 180, 45), texto, estilo);

        estilo.normal.textColor = Color.white;
        GUI.Label(new Rect(10, 10, 180, 45), texto, estilo);
    }
}
