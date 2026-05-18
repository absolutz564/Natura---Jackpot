using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Anima as luzes da borda do jackpot em sequência alternada.
// Basta adicionar este componente no GameObject "SlotFrame" após montar a cena.
public class LightBlinker : MonoBehaviour
{
    [Tooltip("Intervalo em segundos entre cada troca de estado das luzes")]
    public float blinkInterval = 0.35f;

    private List<Image> evenLights = new List<Image>();
    private List<Image> oddLights  = new List<Image>();

    private Color onEven  = new Color(1.00f, 0.98f, 0.80f);
    private Color offEven = new Color(0.60f, 0.58f, 0.35f);
    private Color onOdd   = new Color(1.00f, 0.90f, 0.10f);
    private Color offOdd  = new Color(0.50f, 0.45f, 0.05f);

    private bool phase;
    private float timer;

    private void Awake()
    {
        // Coleta todos os filhos chamados "Light_N"
        for (int i = 0; i < transform.childCount; i++)
        {
            Transform child = transform.GetChild(i);
            if (!child.name.StartsWith("Light_")) continue;

            Image img = child.GetComponent<Image>();
            if (img == null) continue;

            if (i % 2 == 0) evenLights.Add(img);
            else             oddLights.Add(img);
        }
    }

    private void Update()
    {
        timer += Time.deltaTime;
        if (timer < blinkInterval) return;

        timer = 0f;
        phase = !phase;
        ApplyPhase();
    }

    private void ApplyPhase()
    {
        Color colEven = phase ? onEven : offEven;
        Color colOdd  = phase ? offOdd : onOdd;

        foreach (var img in evenLights) img.color = colEven;
        foreach (var img in oddLights)  img.color = colOdd;
    }
}
