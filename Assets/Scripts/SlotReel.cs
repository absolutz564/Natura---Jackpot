using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class SlotReel : MonoBehaviour
{
    [System.Serializable]
    public class ReelItem
    {
        public string label = "Item";
        public Sprite sprite;
        public Color backgroundColor = new Color(0.97f, 0.95f, 0.88f, 0.0f);
    }

    [Header("Itens do Reel")]
    public List<ReelItem> items = new List<ReelItem>();

    [Header("Configurações")]
    public float itemHeight = 170f;
    public float spinSpeed = 3800f;

    [Header("Parada")]
    [Tooltip("Voltas extras antes de parar após clicar. Menor = para mais rápido. 0 = para no alvo mais próximo.")]
    [Range(0f, 3f)]
    public float stopRotations = 1f;

    [Tooltip("Suavidade da desaceleração. 1 = entrada de velocidade contínua (sem solavanco). " +
             "Menor que 1 = parada mais rápida/seca (pequena queda de velocidade ao começar a parar).")]
    [Range(0.4f, 1f)]
    public float decelSmoothness = 1f;

    [Header("Aparência")]
    public bool showLabel = true;

    public event System.Action OnStopped;

    private bool isSpinning;
    private float scrollOffset;
    private int resultIndex;
    private Coroutine stopRoutine;
    private RectTransform[] itemRects;

    public void Initialize()
    {
        if (items == null || items.Count < 2) return;

        foreach (Transform child in transform)
            Destroy(child.gameObject);

        itemRects = new RectTransform[items.Count];

        for (int i = 0; i < items.Count; i++)
        {
            itemRects[i] = CreateItemObject(items[i], i);
        }

        scrollOffset = Random.Range(0, items.Count) * itemHeight;
        UpdateItemPositions();
    }

    private RectTransform CreateItemObject(ReelItem item, int index)
    {
        // Container do item
        GameObject go = new GameObject($"Item_{index}");
        go.transform.SetParent(transform, false);

        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 0.5f);
        rt.anchorMax = new Vector2(1f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(0f, itemHeight);

        // Image bg = go.AddComponent<Image>();
        // bg.color = item.backgroundColor;
        // bg.raycastTarget = false;

        // Determina se o label vai ser exibido
        bool hasLabel = showLabel && !string.IsNullOrEmpty(item.label);

        // Sprite da imagem do ingrediente
        if (item.sprite != null)
        {
            GameObject spriteGo = new GameObject("Sprite");
            spriteGo.transform.SetParent(go.transform, false);
            RectTransform spriteRt = spriteGo.AddComponent<RectTransform>();

            if (hasLabel)
            {
                spriteRt.anchorMin = new Vector2(0.15f, 0.15f);
                spriteRt.anchorMax = new Vector2(0.85f, 0.92f);
            }
            else
            {
                spriteRt.anchorMin = new Vector2(0.15f, 0.08f);
                spriteRt.anchorMax = new Vector2(0.85f, 0.95f);
            }

            spriteRt.offsetMin = Vector2.zero;
            spriteRt.offsetMax = Vector2.zero;
            Image spriteImg = spriteGo.AddComponent<Image>();
            spriteImg.sprite = item.sprite;
            spriteImg.preserveAspect = true;
            spriteImg.raycastTarget = false;
        }
        else
        {
            // Placeholder quando não há sprite
            GameObject placeholder = new GameObject("Placeholder");
            placeholder.transform.SetParent(go.transform, false);
            RectTransform phRt = placeholder.AddComponent<RectTransform>();
            phRt.anchorMin = new Vector2(0.2f, 0.3f);
            phRt.anchorMax = new Vector2(0.8f, 0.85f);
            phRt.offsetMin = Vector2.zero;
            phRt.offsetMax = Vector2.zero;
            Image phImg = placeholder.AddComponent<Image>();
            phImg.color = new Color(0.85f, 0.75f, 0.55f, 0.6f);
            phImg.raycastTarget = false;

            // Ícone do item como texto placeholder
            GameObject iconGo = new GameObject("Icon");
            iconGo.transform.SetParent(placeholder.transform, false);
            RectTransform iconRt = iconGo.AddComponent<RectTransform>();
            iconRt.anchorMin = Vector2.zero;
            iconRt.anchorMax = Vector2.one;
            iconRt.offsetMin = Vector2.zero;
            iconRt.offsetMax = Vector2.zero;
            TextMeshProUGUI iconTxt = iconGo.AddComponent<TextMeshProUGUI>();
            string labelText = string.IsNullOrEmpty(item.label) ? "?" : item.label;
            iconTxt.text = labelText.Substring(0, 1).ToUpper();
            iconTxt.fontSize = 48;
            iconTxt.alignment = TextAlignmentOptions.Center;
            iconTxt.color = new Color(0.5f, 0.35f, 0.1f);
            iconTxt.fontStyle = FontStyles.Bold;
            iconTxt.raycastTarget = false;
        }

        // Label do item — só cria se showLabel == true E label não é vazio
        if (hasLabel)
        {
            GameObject labelGo = new GameObject("Label");
            labelGo.transform.SetParent(go.transform, false);
            RectTransform labelRt = labelGo.AddComponent<RectTransform>();
            labelRt.anchorMin = new Vector2(0f, 0f);
            labelRt.anchorMax = new Vector2(1f, 0.28f);
            labelRt.offsetMin = new Vector2(4f, 2f);
            labelRt.offsetMax = new Vector2(-4f, -2f);
            TextMeshProUGUI labelTxt = labelGo.AddComponent<TextMeshProUGUI>();
            labelTxt.text = item.label.ToUpper();
            labelTxt.fontSize = 14;
            labelTxt.alignment = TextAlignmentOptions.Center;
            labelTxt.color = new Color(0.25f, 0.15f, 0.05f);
            labelTxt.fontStyle = FontStyles.Bold;
            labelTxt.characterSpacing = 3f;
            labelTxt.raycastTarget = false;
        }

        return rt;
    }

    private void Update()
    {
        if (!isSpinning) return;
        if (stopRoutine != null) return;

        scrollOffset += spinSpeed * Time.deltaTime;
        UpdateItemPositions();
    }

    private void UpdateItemPositions()
    {
        if (itemRects == null) return;

        int N = items.Count;
        float totalHeight = N * itemHeight;

        for (int i = 0; i < N; i++)
        {
            if (itemRects[i] == null) continue;

            // items.Count * i - scrollOffset  → itens descem conforme scrollOffset aumenta
            float y = i * itemHeight - scrollOffset;

            // Normaliza para o range [-totalHeight/2, totalHeight/2]
            y = y % totalHeight;
            if (y > totalHeight / 2f) y -= totalHeight;
            if (y < -totalHeight / 2f) y += totalHeight;

            itemRects[i].anchoredPosition = new Vector2(0f, y);
        }
    }

    public void StartSpinning()
    {
        if (stopRoutine != null)
        {
            StopCoroutine(stopRoutine);
            stopRoutine = null;
        }

        isSpinning = true;
        scrollOffset %= (items.Count * itemHeight);
    }

    public void StopSpinning(int target = -1)
    {
        if (!isSpinning) return;
        resultIndex = target < 0 ? Random.Range(0, items.Count) : Mathf.Clamp(target, 0, items.Count - 1);
        stopRoutine = StartCoroutine(DecelerateAndSnap());
    }

    private IEnumerator DecelerateAndSnap()
    {
        int N = items.Count;
        float totalHeight = N * itemHeight;

        // Calcula o scrollOffset alvo: quando scrollOffset = resultIndex * itemHeight,
        // item[resultIndex].y = resultIndex*H - scrollOffset = 0 → centralizado ✓
        float targetMod = resultIndex * itemHeight;
        float currentMod = scrollOffset % totalHeight;
        float dist = (targetMod - currentMod + totalHeight) % totalHeight;

        // Adiciona as voltas extras configuráveis (controla quanto roda antes de parar)
        dist += stopRotations * totalHeight;

        float startOffset = scrollOffset;
        float finalOffset = scrollOffset + dist;

        // duration calculado para que a velocidade inicial da curva ease-out cúbica
        // seja igual a spinSpeed: d/dt[lerp(0,dist,1-(1-t)^3)] @ t=0 = dist*3/duration
        // → duration = dist*3/spinSpeed  dá entrada de velocidade contínua (sem solavanco).
        // decelSmoothness < 1 encurta a duração → parada mais seca (leve queda de velocidade ao iniciar).
        float duration = dist * 3f / spinSpeed * decelSmoothness;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            scrollOffset = Mathf.Lerp(startOffset, finalOffset, eased);
            UpdateItemPositions();
            yield return null;
        }

        scrollOffset = finalOffset;
        UpdateItemPositions();
        isSpinning = false;
        stopRoutine = null;

        OnStopped?.Invoke();
    }

    public int GetResult() => resultIndex;
    public bool IsBusy() => isSpinning || stopRoutine != null;
}
