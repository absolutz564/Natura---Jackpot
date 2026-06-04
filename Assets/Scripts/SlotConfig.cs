using System.IO;
using UnityEngine;

// Dados de configuração lidos de um arquivo JSON externo (StreamingAssets),
// editável sem precisar gerar um novo build.
[System.Serializable]
public class SlotConfig
{
    [Tooltip("Chance de NÃO dar match (derrota).")]
    public float probNoMatch = 70f;

    [Tooltip("Chance de dar match normal (vitória comum).")]
    public float probMatchNormal = 25f;

    [Tooltip("Chance de dar Jackpot (vitória no item especial).")]
    public float probJackpot = 5f;
}

public static class SlotConfigLoader
{
    public const string FileName = "slot_config.json";

    // Pasta onde o config é lido/gerado:
    //  - No build:  Application.dataPath = ...\NaturaJackpot_Data → o pai é a pasta do .exe.
    //  - No Editor: Application.dataPath = ...\NaturaJackpot\Assets → o pai é a raiz do projeto.
    // Nos dois casos, o pai de dataPath é o lugar certo.
    public static string ConfigDir => Directory.GetParent(Application.dataPath).FullName;

    public static string FilePath => Path.Combine(ConfigDir, FileName);

    // Lê o arquivo. Se não existir, gera um com os valores padrão.
    // Em caso de erro, retorna o fallback (mantém o jogo funcionando).
    public static SlotConfig Load(SlotConfig fallback = null)
    {
        fallback ??= new SlotConfig();

        try
        {
            string path = FilePath;

            if (!File.Exists(path))
            {
                Save(fallback);
                Debug.Log($"[SlotConfig] Arquivo criado em: {path}");
                return fallback;
            }

            string json = File.ReadAllText(path);
            SlotConfig cfg = JsonUtility.FromJson<SlotConfig>(json);

            if (cfg == null)
            {
                Debug.LogWarning("[SlotConfig] JSON inválido. Usando valores padrão.");
                return fallback;
            }

            return cfg;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[SlotConfig] Falha ao ler config: {e.Message}. Usando valores padrão.");
            return fallback;
        }
    }

    public static void Save(SlotConfig cfg)
    {
        try
        {
            string dir = Application.streamingAssetsPath;
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

            string json = JsonUtility.ToJson(cfg, true);
            File.WriteAllText(FilePath, json);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[SlotConfig] Falha ao salvar config: {e.Message}");
        }
    }
}
