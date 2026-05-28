using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class SlotMachineManager : MonoBehaviour
{
    [Header("Reels")]
    public SlotReel reel1;
    public SlotReel reel2;
    public SlotReel reel3;

    [Header("UI")]
    public Button actionButton;
    public Image buttonImage;
    public TextMeshProUGUI buttonHintText;
    public GameObject resultPanel;
    public Image resultImage;
    public Sprite winSprite;
    public Sprite loseSprite;

    [Header("Confetti")]
    public ConfettiSystem confettiSystem;

    [Header("Efeitos de brilho (LightVFX)")]
    public GameObject[] effectsShine;

    [Header("Chance de vitória (0 = nunca, 100 = sempre)")]
    public int winChance = 50;

    [Header("Cores do botão")]
    public Color colorNormal = new Color(0.85f, 0.05f, 0.05f);
    public Color colorDisabled = new Color(0.55f, 0.55f, 0.55f);

    private enum GameState { Idle, AllSpinning, Reel1Stopped, Reel2Stopped, ShowResult }
    private GameState state = GameState.Idle;

    private bool isWinRound;
    private int targetReel1, targetReel2, targetReel3;

    private Coroutine shineRoutine;

    private void Start()
    {
        FixCanvasForParticles();
        FixParticleSortingOrder();

        reel1?.Initialize();
        reel2?.Initialize();
        reel3?.Initialize();

        if (actionButton != null)
            actionButton.onClick.AddListener(OnButtonPressed);

        if (resultPanel != null)
            resultPanel.SetActive(false);

        SetButtonEnabled(true);
        UpdateHintText();
        StartShine();
    }

    // Muda o Canvas de Screen Space Overlay para Screen Space Camera,
    // que é o único modo onde partículas em world space conseguem aparecer na frente da UI.
    private void FixCanvasForParticles()
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas == null) canvas = FindObjectOfType<Canvas>();
        if (canvas == null) return;

        Canvas root = canvas.rootCanvas;
        root.renderMode = RenderMode.ScreenSpaceCamera;
        root.worldCamera = Camera.main;
        root.planeDistance = 100f;
    }

    // Garante que os renderers de partículas ficam na frente do canvas.
    private void FixParticleSortingOrder()
    {
        if (effectsShine == null) return;
        foreach (var go in effectsShine)
        {
            if (go == null) continue;
            foreach (var psr in go.GetComponentsInChildren<ParticleSystemRenderer>(true))
            {
                psr.sortingOrder = 200;
            }
        }
    }

    // ── Efeito de brilho aleatório ────────────────────────────────────────────

    private void StartShine()
    {
        if (effectsShine == null || effectsShine.Length == 0) return;
        if (shineRoutine != null) StopCoroutine(shineRoutine);
        shineRoutine = StartCoroutine(RandomShineLoop());
    }

    private void StopShine()
    {
        if (shineRoutine != null)
        {
            StopCoroutine(shineRoutine);
            shineRoutine = null;
        }
        if (effectsShine == null) return;
        foreach (var go in effectsShine)
            if (go != null) go.SetActive(false);
    }

    private IEnumerator RandomShineLoop()
    {
        // Índices embaralhados para seleção aleatória sem repetição imediata
        List<int> pool = new List<int>(effectsShine.Length);

        while (true)
        {
            // Desativa todos
            foreach (var go in effectsShine)
                if (go != null) go.SetActive(false);

            // Monta pool embaralhado
            pool.Clear();
            for (int i = 0; i < effectsShine.Length; i++) pool.Add(i);
            Shuffle(pool);

            // Ativa um subconjunto aleatório (entre 20% e 60% dos lights)
            int count = Random.Range(Mathf.Max(1, effectsShine.Length / 5),
                                     Mathf.Max(2, effectsShine.Length * 3 / 5));
            for (int i = 0; i < count; i++)
            {
                var go = effectsShine[pool[i]];
                if (go != null) go.SetActive(true);
            }

            yield return new WaitForSeconds(Random.Range(0.3f, 0.6f));
        }
    }

    private static void Shuffle(List<int> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    // ── Botão ─────────────────────────────────────────────────────────────────

    private void OnButtonPressed()
    {
        if (!resultPanel.activeSelf) {
            switch (state)
            {
                case GameState.Idle:        SpinAll();   break;
                case GameState.AllSpinning: StopReel1(); break;
                case GameState.Reel1Stopped:StopReel2(); break;
                case GameState.Reel2Stopped:StopReel3(); break;
                case GameState.ShowResult:  ResetGame(); break;
            }
        }
    }

    // ── Spin ──────────────────────────────────────────────────────────────────

    private void SpinAll()
    {
        // Decide o resultado ANTES de girar para garantir match real nos reels
        isWinRound = Random.Range(0, 100) < winChance;

        if (isWinRound)
        {
            int t = Random.Range(0, reel1.items.Count);
            targetReel1 = targetReel2 = targetReel3 = t;
        }
        else
        {
            targetReel1 = Random.Range(0, reel1.items.Count);
            targetReel2 = Random.Range(0, reel2.items.Count);
            // Garante que o reel3 seja diferente do reel1 (evita vitória acidental)
            do { targetReel3 = Random.Range(0, reel3.items.Count); }
            while (reel3.items.Count > 1 && targetReel3 == targetReel1);
        }

        reel1?.StartSpinning();
        reel2?.StartSpinning();
        reel3?.StartSpinning();
        state = GameState.AllSpinning;
        UpdateHintText();
    }

    // ── Stop individual ───────────────────────────────────────────────────────

    private void StopReel1()
    {
        SetButtonEnabled(false);
        reel1.OnStopped += OnReel1Done;
        reel1.StopSpinning(targetReel1);
        state = GameState.Reel1Stopped;
        UpdateHintText();
    }

    private void OnReel1Done()
    {
        reel1.OnStopped -= OnReel1Done;
        SetButtonEnabled(true);
    }

    private void StopReel2()
    {
        SetButtonEnabled(false);
        reel2.OnStopped += OnReel2Done;
        reel2.StopSpinning(targetReel2);
        state = GameState.Reel2Stopped;
        UpdateHintText();
    }

    private void OnReel2Done()
    {
        reel2.OnStopped -= OnReel2Done;
        SetButtonEnabled(true);
    }

    private void StopReel3()
    {
        SetButtonEnabled(false);
        reel3.OnStopped += OnReel3Done;
        reel3.StopSpinning(targetReel3);
        state = GameState.ShowResult;
        UpdateHintText();
    }

    private void OnReel3Done()
    {
        reel3.OnStopped -= OnReel3Done;
        SetButtonEnabled(true);
        StartCoroutine(WaitToShowResult());
    }

    IEnumerator WaitToShowResult()
    {
        yield return new WaitForSeconds(1f);
        ShowResult();
    }

    // ── Resultado ─────────────────────────────────────────────────────────────

    private void ShowResult()
    {
        bool win = isWinRound;

        if (resultPanel != null)
        {
            resultPanel.SetActive(true);
            Image panelImg = resultPanel.GetComponent<Image>();
        }

        if (resultImage != null)
            resultImage.sprite = win ? winSprite : loseSprite;

        StopShine();

        if (win)
            confettiSystem?.PlayConfetti();

        UpdateHintText();
    }

    private void ResetGame()
    {
        if (resultPanel != null)
            resultPanel.SetActive(false);

        confettiSystem?.StopConfetti();
        StartShine();

        state = GameState.Idle;
        UpdateHintText();
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private void SetButtonEnabled(bool enabled)
    {
        if (actionButton != null)
            actionButton.interactable = enabled;

        if (buttonImage != null)
            buttonImage.color = enabled ? colorNormal : colorDisabled;
    }

    private void UpdateHintText()
    {
        if (buttonHintText == null) return;

        buttonHintText.text = state switch
        {
            GameState.Idle          => "APERTE  ●  PARA ESCOLHER",
            GameState.AllSpinning   => "APERTE  ●  PARAR 1",
            GameState.Reel1Stopped  => "APERTE  ●  PARAR 2",
            GameState.Reel2Stopped  => "APERTE  ●  PARAR 3",
            GameState.ShowResult    => "APERTE  ●  CONTINUAR",
            _                       => "APERTE  ●  PARA ESCOLHER"
        };
    }
}
