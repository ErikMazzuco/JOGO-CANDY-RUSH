using System.Globalization;
using UnityEngine;

// Recordes salvos no PC (PlayerPrefs): mais sushis pegos numa corrida
// e o melhor tempo de uma vitória (chegar com todos os sushis).
public static class Recordes
{
    const string CHAVE_SUSHIS = "recorde_sushis";
    const string CHAVE_TEMPO = "recorde_tempo";

    public static int MelhorSushis { get { return PlayerPrefs.GetInt(CHAVE_SUSHIS, 0); } }

    // -1 = ainda não ganhou nenhuma vez
    public static float MelhorTempo { get { return PlayerPrefs.GetFloat(CHAVE_TEMPO, -1f); } }
    public static bool TemTempo { get { return MelhorTempo > 0f; } }

    // devolve true se for recorde novo
    public static bool RegistrarSushis(int pegos)
    {
        if (pegos <= MelhorSushis) return false;
        PlayerPrefs.SetInt(CHAVE_SUSHIS, pegos);
        PlayerPrefs.Save();
        return true;
    }

    // devolve true se for recorde novo
    public static bool RegistrarTempo(float segundos)
    {
        if (TemTempo && segundos >= MelhorTempo) return false;
        PlayerPrefs.SetFloat(CHAVE_TEMPO, segundos);
        PlayerPrefs.Save();
        return true;
    }

    public static void Zerar()
    {
        PlayerPrefs.DeleteKey(CHAVE_SUSHIS);
        PlayerPrefs.DeleteKey(CHAVE_TEMPO);
        PlayerPrefs.Save();
    }

    // 83.4 segundos -> "1:23.4"
    public static string Formatar(float segundos)
    {
        if (segundos < 0f) segundos = 0f;
        int minutos = Mathf.FloorToInt(segundos / 60f);
        float resto = segundos - minutos * 60f;
        return minutos + ":" + resto.ToString("00.0", CultureInfo.InvariantCulture);
    }
}
