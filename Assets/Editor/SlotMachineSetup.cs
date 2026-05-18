using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEngine.UI;
using TMPro;
using UnityEngine.EventSystems;
using UnityEditor.SceneManagement;

public static class SlotMachineSetup
{
    // ── Menu principal ────────────────────────────────────────────────────────

    [MenuItem("Jackpot/Montar Cena Jackpot (Portrait)", false, 0)]
    public static void BuildScene()
    {
        if (EditorUtility.DisplayDialog("Montar Cena",
            "Isso vai criar toda a hierarquia do Jackpot na cena atual (portrait 1080x1920).\nContinuar?",
            "Sim", "Cancelar") == false) return;

        // Remove canvas existente para rebuild limpo
        GameObject existing = GameObject.Find("Canvas_Jackpot");
        if (existing != null)
            Object.DestroyImmediate(existing);

        // Garante EventSystem
        EnsureEventSystem();

        // ── Canvas raiz ───────────────────────────────────────────────────────
        GameObject canvasGo = CreateCanvas();

        // ── FUNDO laranja Natura ──────────────────────────────────────────────
        GameObject bg = MakeImage(canvasGo, "Background", NaturaOrange());
        Stretch(bg);
        bg.GetComponent<Image>().raycastTarget = false;

        // ── LOGO NATURA (topo, y: 0.88-0.97) ─────────────────────────────────
        GameObject logoArea = new GameObject("LogoArea");
        logoArea.transform.SetParent(canvasGo.transform, false);
        logoArea.AddComponent<RectTransform>();
        SetAnchors(logoArea, 0.1f, 0.88f, 0.9f, 0.97f);

        GameObject logoText = MakeTmpText(logoArea, "NaturaLogo", "✿ natura", 40f);
        SetAnchors(logoText, 0f, 0.45f, 1f, 1f);
        TextMeshProUGUI logoTmp = logoText.GetComponent<TextMeshProUGUI>();
        logoTmp.color = Color.white;
        logoTmp.fontStyle = FontStyles.Bold;
        logoTmp.alignment = TextAlignmentOptions.Center;

        GameObject taglineText = MakeTmpText(logoArea, "Tagline", "Game sem fins lucrativos.", 14f);
        SetAnchors(taglineText, 0f, 0f, 1f, 0.45f);
        TextMeshProUGUI taglineTmp = taglineText.GetComponent<TextMeshProUGUI>();
        taglineTmp.color = Color.white;
        taglineTmp.fontStyle = FontStyles.Italic;
        taglineTmp.alignment = TextAlignmentOptions.Center;

        // ── MOLDURA SLOT MACHINE (x: 0.06-0.94, y: 0.17-0.87) ───────────────
        GameObject frame = MakeImage(canvasGo, "SlotFrame", CreamColor());
        SetAnchors(frame, 0.06f, 0.17f, 0.94f, 0.87f);
        AddOutline(frame, new Color(0.75f, 0.60f, 0.35f), 5);

        // Luzes ao redor da moldura
        CreateLights(frame);

        // Animação de piscar nas luzes
        frame.AddComponent<LightBlinker>();

        // ── ÁREA INTERNA DOS SLOTS (x: 0.06-0.94, y: 0.06-0.94 do frame) ────
        GameObject innerSlot = MakeImage(frame, "InnerSlotArea", new Color(0.95f, 0.90f, 0.78f, 1f));
        SetAnchors(innerSlot, 0.06f, 0.06f, 0.94f, 0.94f);
        innerSlot.GetComponent<Image>().raycastTarget = false;

        // ── 3 REELS EMPILHADOS VERTICALMENTE ─────────────────────────────────
        // Reel 1 (topo):    y 0.68-0.99
        // Reel 2 (meio):    y 0.34-0.66
        // Reel 3 (base):    y 0.01-0.32
        float[] reelMinY = { 0.68f, 0.34f, 0.01f };
        float[] reelMaxY = { 0.99f, 0.66f, 0.32f };
        SlotReel[] reels = new SlotReel[3];

        List<SlotReel.ReelItem> defaultItems = BuildDefaultItems();

        for (int i = 0; i < 3; i++)
        {
            GameObject reelGo = new GameObject($"Reel{i + 1}");
            reelGo.transform.SetParent(innerSlot.transform, false);
            reelGo.AddComponent<RectTransform>();

            // Máscara para recortar o scroll
            Image maskImg = reelGo.AddComponent<Image>();
            maskImg.color = new Color(0.98f, 0.97f, 0.93f, 1f);
            maskImg.raycastTarget = false;
            Mask mask = reelGo.AddComponent<Mask>();
            mask.showMaskGraphic = false;

            SetAnchors(reelGo, 0f, reelMinY[i], 1f, reelMaxY[i]);

            SlotReel reel = reelGo.AddComponent<SlotReel>();
            reel.itemHeight = 310f;
            Undo.RecordObject(reel, "Setup reel items");
            reel.items = defaultItems;
            EditorUtility.SetDirty(reelGo);
            reels[i] = reel;
        }

        // Separadores horizontais dourados entre os reels
        CreateHorizontalSeparator(innerSlot, "SepTop",    0.66f, 0.67f);
        CreateHorizontalSeparator(innerSlot, "SepBottom", 0.33f, 0.34f);

        // ── HINT TEXT (acima do botão, y: 0.15-0.17 no canvas) ───────────────
        GameObject hintGo = MakeTmpText(canvasGo, "HintText", "APERTE  ●  PARA ESCOLHER", 13f);
        SetAnchors(hintGo, 0.05f, 0.15f, 0.95f, 0.17f);
        TextMeshProUGUI hintTmp = hintGo.GetComponent<TextMeshProUGUI>();
        hintTmp.alignment = TextAlignmentOptions.Center;
        hintTmp.color = Color.white;
        hintTmp.fontStyle = FontStyles.Bold;
        hintTmp.characterSpacing = 2f;

        // ── FAIXA INFERIOR COM BOTÃO (y: 0.02-0.14 no canvas) ────────────────
        GameObject bottomStrip = MakeImage(canvasGo, "BottomStrip", new Color(0.94f, 0.84f, 0.62f, 1f));
        SetAnchors(bottomStrip, 0.04f, 0.02f, 0.96f, 0.14f);
        AddOutline(bottomStrip, new Color(0.80f, 0.60f, 0.20f), 3);

        // Texto "APERTE" (esquerda)
        GameObject aperteGo = MakeTmpText(bottomStrip, "AperteText", "APERTE", 18f);
        SetAnchors(aperteGo, 0.02f, 0.1f, 0.38f, 0.9f);
        TextMeshProUGUI aperteTmp = aperteGo.GetComponent<TextMeshProUGUI>();
        aperteTmp.alignment = TextAlignmentOptions.Center;
        aperteTmp.color = new Color(0.35f, 0.18f, 0.04f);
        aperteTmp.fontStyle = FontStyles.Bold;

        // Botão vermelho circular (centro: x 0.42-0.58, y 0.08-0.92 do strip)
        GameObject buttonGo = new GameObject("ActionButton");
        buttonGo.transform.SetParent(bottomStrip.transform, false);
        buttonGo.AddComponent<RectTransform>();
        SetAnchors(buttonGo, 0.42f, 0.08f, 0.58f, 0.92f);

        Image btnImg = buttonGo.AddComponent<Image>();
        btnImg.color = new Color(0.85f, 0.04f, 0.04f);

        Button btn = buttonGo.AddComponent<Button>();
        ColorBlock cb = btn.colors;
        cb.normalColor      = new Color(0.85f, 0.04f, 0.04f);
        cb.highlightedColor = new Color(1.00f, 0.25f, 0.25f);
        cb.pressedColor     = new Color(0.55f, 0.02f, 0.02f);
        cb.disabledColor    = new Color(0.50f, 0.50f, 0.50f);
        btn.colors = cb;

        // Aro branco em volta do botão
        AddOutline(buttonGo, Color.white, 4);

        // Brilho interno do botão
        GameObject shine = MakeImage(buttonGo, "Shine", new Color(1f, 0.4f, 0.4f, 0.55f));
        SetAnchors(shine, 0.15f, 0.55f, 0.65f, 0.90f);
        shine.GetComponent<Image>().raycastTarget = false;

        // Texto "PARA ESCOLHER" (direita)
        GameObject escolherGo = MakeTmpText(bottomStrip, "EscolherText", "PARA ESCOLHER", 18f);
        SetAnchors(escolherGo, 0.62f, 0.1f, 0.98f, 0.9f);
        TextMeshProUGUI escolherTmp = escolherGo.GetComponent<TextMeshProUGUI>();
        escolherTmp.alignment = TextAlignmentOptions.Center;
        escolherTmp.color = new Color(0.35f, 0.18f, 0.04f);
        escolherTmp.fontStyle = FontStyles.Bold;

        // ── PAINEL DE RESULTADO (overlay full-screen, oculto por padrão) ──────
        GameObject resultPanel = MakeImage(canvasGo, "ResultPanel", new Color(0.82f, 0.28f, 0.06f, 0.97f));
        Stretch(resultPanel);

        // Logo no painel de resultado (duplicado)
        GameObject resLogoArea = new GameObject("LogoArea");
        resLogoArea.transform.SetParent(resultPanel.transform, false);
        resLogoArea.AddComponent<RectTransform>();
        SetAnchors(resLogoArea, 0.1f, 0.88f, 0.9f, 0.97f);

        GameObject resLogoText = MakeTmpText(resLogoArea, "NaturaLogo", "✿ natura", 40f);
        SetAnchors(resLogoText, 0f, 0.45f, 1f, 1f);
        TextMeshProUGUI resLogoTmp = resLogoText.GetComponent<TextMeshProUGUI>();
        resLogoTmp.color = Color.white;
        resLogoTmp.fontStyle = FontStyles.Bold;
        resLogoTmp.alignment = TextAlignmentOptions.Center;

        GameObject resTagline = MakeTmpText(resLogoArea, "Tagline", "Game sem fins lucrativos.", 14f);
        SetAnchors(resTagline, 0f, 0f, 1f, 0.45f);
        TextMeshProUGUI resTaglineTmp = resTagline.GetComponent<TextMeshProUGUI>();
        resTaglineTmp.color = Color.white;
        resTaglineTmp.fontStyle = FontStyles.Italic;
        resTaglineTmp.alignment = TextAlignmentOptions.Center;

        // Texto grande de resultado (y: 0.55-0.70)
        GameObject resultTextGo = MakeTmpText(resultPanel, "ResultText", "PARABÉNS!", 72f);
        SetAnchors(resultTextGo, 0.05f, 0.55f, 0.95f, 0.70f);
        TextMeshProUGUI resTmp = resultTextGo.GetComponent<TextMeshProUGUI>();
        resTmp.alignment = TextAlignmentOptions.Center;
        resTmp.color = new Color(1f, 0.9f, 0.1f);
        resTmp.fontStyle = FontStyles.Bold;

        // Texto subtítulo (y: 0.42-0.55)
        GameObject subtitleGo = MakeTmpText(resultPanel, "ResultSubtitle", "Você acertou todos os ingredientes!", 22f);
        SetAnchors(subtitleGo, 0.05f, 0.42f, 0.95f, 0.55f);
        TextMeshProUGUI subtitleTmp = subtitleGo.GetComponent<TextMeshProUGUI>();
        subtitleTmp.alignment = TextAlignmentOptions.Center;
        subtitleTmp.color = Color.white;

        // Sistema de confetti no painel de resultado
        ConfettiSystem confetti = resultPanel.AddComponent<ConfettiSystem>();

        resultPanel.SetActive(false);

        // ── MANAGER ──────────────────────────────────────────────────────────
        GameObject managerGo = new GameObject("SlotMachineManager");
        SlotMachineManager manager = managerGo.AddComponent<SlotMachineManager>();
        manager.reel1 = reels[0];
        manager.reel2 = reels[1];
        manager.reel3 = reels[2];
        manager.actionButton = btn;
        manager.buttonImage = btnImg;
        manager.buttonHintText = hintTmp;
        manager.resultPanel = resultPanel;
        // manager.resultText = resTmp;
        // manager.resultSubtitle = subtitleTmp;
        manager.confettiSystem = confetti;

        // Marca a cena como modificada
        EditorUtility.SetDirty(canvasGo);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

        Selection.activeGameObject = canvasGo;

        Debug.Log("Cena do Jackpot (Portrait Natura) montada com sucesso! " +
                  "Pressione Play para jogar.\n" +
                  "Sprites carregados de Assets/Sprites/items/. " +
                  "Se os sprites nao aparecerem, verifique o TextureType = Sprite no Inspector.");
    }

    // ── Canvas 1080×1920 ─────────────────────────────────────────────────────

    static GameObject CreateCanvas()
    {
        GameObject go = new GameObject("Canvas_Jackpot");
        Canvas c = go.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 0;

        CanvasScaler cs = go.AddComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1080f, 1920f);
        cs.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        cs.matchWidthOrHeight = 0.5f;

        go.AddComponent<GraphicRaycaster>();
        return go;
    }

    static void EnsureEventSystem()
    {
        if (Object.FindObjectOfType<EventSystem>() != null) return;
        GameObject es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
        es.AddComponent<StandaloneInputModule>();
    }

    // ── Helpers de criação de UI ──────────────────────────────────────────────

    static GameObject MakeImage(GameObject parent, string name, Color color)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        go.AddComponent<RectTransform>();
        Image img = go.AddComponent<Image>();
        img.color = color;
        return go;
    }

    static GameObject MakeTmpText(GameObject parent, string name, string text, float size)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        go.AddComponent<RectTransform>();
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = Color.white;
        tmp.raycastTarget = false;
        return go;
    }

    static void SetAnchors(GameObject go, float minX, float minY, float maxX, float maxY)
    {
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(minX, minY);
        rt.anchorMax = new Vector2(maxX, maxY);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    static void Stretch(GameObject go)
    {
        SetAnchors(go, 0f, 0f, 1f, 1f);
    }

    static void AddOutline(GameObject go, Color color, int distance)
    {
        Outline ol = go.AddComponent<Outline>();
        ol.effectColor = color;
        ol.effectDistance = new Vector2(distance, -distance);
    }

    // ── Separador horizontal dourado entre reels ──────────────────────────────

    static void CreateHorizontalSeparator(GameObject parent, string name, float minY, float maxY)
    {
        GameObject sep = MakeImage(parent, name, new Color(0.80f, 0.62f, 0.18f, 1f));
        SetAnchors(sep, 0f, minY, 1f, maxY);
        sep.GetComponent<Image>().raycastTarget = false;
    }

    // ── Luzes ao redor da moldura (portrait) ─────────────────────────────────

    static void CreateLights(GameObject frame)
    {
        List<Vector2> positions = new List<Vector2>();

        // Borda superior (7 luzes)
        for (int i = 0; i <= 6; i++)
            positions.Add(new Vector2(0.08f + i * 0.14f, 0.965f));

        // Borda inferior (7 luzes)
        for (int i = 0; i <= 6; i++)
            positions.Add(new Vector2(0.08f + i * 0.14f, 0.025f));

        // Borda esquerda (3 luzes)
        positions.Add(new Vector2(0.030f, 0.75f));
        positions.Add(new Vector2(0.030f, 0.50f));
        positions.Add(new Vector2(0.030f, 0.25f));

        // Borda direita (3 luzes)
        positions.Add(new Vector2(0.970f, 0.75f));
        positions.Add(new Vector2(0.970f, 0.50f));
        positions.Add(new Vector2(0.970f, 0.25f));

        float hw = 0.022f; // half-width normalizado
        float hh = 0.012f; // half-height normalizado (moldura é tall, então menor)

        for (int i = 0; i < positions.Count; i++)
        {
            Vector2 p = positions[i];
            GameObject light = MakeImage(frame, $"Light_{i}", LightColor(i));
            SetAnchors(light, p.x - hw, p.y - hh, p.x + hw, p.y + hh);
            AddOutline(light, new Color(0.9f, 0.7f, 0.0f), 2);
            light.GetComponent<Image>().raycastTarget = false;
        }
    }

    // ── Carregamento de sprites ───────────────────────────────────────────────

    static Sprite LoadOrImportSprite(string assetPath)
    {
        TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer != null && importer.textureType != TextureImporterType.Sprite)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
    }

    // ── Itens padrão dos reels ────────────────────────────────────────────────

    static List<SlotReel.ReelItem> BuildDefaultItems()
    {
        string[] spritePaths = {
            "Assets/Sprites/items/Artboard 1@2x 1.png",
            "Assets/Sprites/items/Artboard 1 copy@2x 1.png",
            "Assets/Sprites/items/Artboard 1 copy 2@2x 1.png",
            "Assets/Sprites/items/Artboard 1 copy 3@2x 1.png",
            "Assets/Sprites/items/Artboard 1 copy 6@2x 1.png",
            "Assets/Sprites/items/Artboard 1 copy 12@2x 1.png",
            "Assets/Sprites/items/Artboard 1 copy 18@2x 1.png",
        };

        Color cream = new Color(0.98f, 0.97f, 0.93f);
        List<SlotReel.ReelItem> list = new List<SlotReel.ReelItem>();

        foreach (string path in spritePaths)
        {
            Sprite sp = LoadOrImportSprite(path);
            list.Add(new SlotReel.ReelItem
            {
                label = "",
                backgroundColor = cream,
                sprite = sp
            });
        }

        return list;
    }

    // ── Cores ─────────────────────────────────────────────────────────────────

    static Color NaturaOrange()
    {
        return new Color(0.82f, 0.28f, 0.06f);
    }

    static Color CreamColor()
    {
        return new Color(0.95f, 0.88f, 0.72f);
    }

    static Color LightColor(int index)
    {
        return index % 2 == 0
            ? new Color(1.00f, 0.98f, 0.80f)   // branco-quente
            : new Color(1.00f, 0.90f, 0.10f);   // amarelo-ouro
    }
}
