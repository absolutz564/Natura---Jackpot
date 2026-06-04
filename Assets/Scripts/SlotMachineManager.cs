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

    [Header("Probabilidades de outcome (auto-normalizadas — não precisam somar 100)")]
    [Range(0f, 100f)] public float probNoMatch       = 70f;  // outcome 0
    [Range(0f, 100f)] public float probMatchNormal   = 25f;  // outcome 1
    [Range(0f, 100f)] public float probJackpot       = 5f;   // outcome 2

    [Tooltip("Os valores acima são apenas o FALLBACK: na 1ª execução geram o StreamingAssets/slot_config.json. " +
             "Depois disso, o arquivo manda — edite-o sem gerar build.")]
    public bool reloadConfigEachRound = true;

    [Header("Item de jackpot")]
    [Tooltip("Índice (em SlotReel.items) do símbolo que representa o JACKPOT máximo.")]
    public int jackpotItemIndex = 0;

    [Header("Cores do botão")]
    public Color colorNormal = new Color(0.85f, 0.05f, 0.05f);
    public Color colorDisabled = new Color(0.85f, 0.05f, 0.05f);

    private enum GameState { Idle, AllSpinning, Reel1Stopped, Reel2Stopped, ShowResult }
    private GameState state = GameState.Idle;

    private int outcome;                                         // 0=sem match, 1=3 normais, 2=jackpot
    private int targetReel1, targetReel2, targetReel3;
    private bool previewReady;                                   // bloqueia spin até preview chegar do servidor
    private float roundStartTime;

    private Coroutine shineRoutine;

    private void Start()
    {
        LoadConfig();

        FixCanvasForParticles();
        FixParticleSortingOrder();

        reel1?.Initialize();
        reel2?.Initialize();
        reel3?.Initialize();

        if (actionButton != null)
            actionButton.onClick.AddListener(OnButtonPressed);

        if (resultPanel != null)
            resultPanel.SetActive(false);

        UpdateHintText();
        StartShine();

        // Regra do servidor: botão só libera depois do preview chegar.
        SetButtonEnabled(false);
        RefreshPreview();
    }

    private void RefreshPreview()
    {
        previewReady = false;
        SetButtonEnabled(false);

        if (PrizeManager.Instance == null)
        {
            // Failsafe: sem PrizeManager (cena de teste), libera o botão pra não travar.
            previewReady = true;
            SetButtonEnabled(true);
            return;
        }

        PrizeManager.Instance.gameType = PrizeManager.GameTypeOption.JACKPOT_ROSACEA;
        PrizeManager.Instance.FetchPreview(p =>
        {
            previewReady = true;
            SetButtonEnabled(true);
            if (p?.preview != null)
                Debug.Log($"[Jackpot] Preview: tier={p.targetTierLabel} candidato={p.preview.candidateGiftName} chance={p.preview.chancePct:F1}%");
        });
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
        // Sem preview confirmado, não gira (regra do servidor).
        if (!previewReady) return;

        // Recarrega o JSON pra valer edições feitas com o jogo aberto.
        if (reloadConfigEachRound) LoadConfig();

        roundStartTime = Time.time;

        // Decide outcome ANTES de girar pra forçar o visual a casar com o resultado
        outcome = RollOutcome();

        int count = Mathf.Min(reel1.items.Count, Mathf.Min(reel2.items.Count, reel3.items.Count));
        int jackpotIdx = Mathf.Clamp(jackpotItemIndex, 0, count - 1);

        if (outcome == 2)
        {
            targetReel1 = targetReel2 = targetReel3 = jackpotIdx;
        }
        else if (outcome == 1)
        {
            // 3 iguais de qualquer item NÃO jackpot
            int idx;
            do { idx = Random.Range(0, count); }
            while (idx == jackpotIdx && count > 1);
            targetReel1 = targetReel2 = targetReel3 = idx;
        }
        else
        {
            // Sem match — garante que o reel3 difere dos demais
            targetReel1 = Random.Range(0, reel1.items.Count);
            targetReel2 = Random.Range(0, reel2.items.Count);
            do { targetReel3 = Random.Range(0, reel3.items.Count); }
            while (reel3.items.Count > 1 && targetReel3 == targetReel1 && targetReel1 == targetReel2);
        }

        reel1?.StartSpinning();
        reel2?.StartSpinning();
        reel3?.StartSpinning();
        state = GameState.AllSpinning;
        UpdateHintText();
    }

    // ── Config externo (StreamingAssets/slot_config.json) ─────────────────────

    // Lê o JSON e aplica nas probabilidades. Usa os valores atuais do Inspector
    // como fallback (e como conteúdo do arquivo gerado na 1ª execução).
    private void LoadConfig()
    {
        SlotConfig fallback = new SlotConfig
        {
            probNoMatch     = probNoMatch,
            probMatchNormal = probMatchNormal,
            probJackpot     = probJackpot,
        };

        SlotConfig cfg = SlotConfigLoader.Load(fallback);

        probNoMatch     = cfg.probNoMatch;
        probMatchNormal = cfg.probMatchNormal;
        probJackpot     = cfg.probJackpot;
    }

    // Sorteia outcome 0/1/2 com as probabilidades normalizadas
    private int RollOutcome()
    {
        float total = Mathf.Max(0.0001f, probNoMatch + probMatchNormal + probJackpot);
        float r = Random.Range(0f, total);
        if (r < probNoMatch) return 0;
        if (r < probNoMatch + probMatchNormal) return 1;
        return 2;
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
        StopShine();

        // Durante a espera (servidor + download da imagem) o painel fica fechado
        // e o botão bloqueado pra não pular a tela antes da hora.
        SetButtonEnabled(false);

        // Quem decide win/lose visual é o servidor — não o outcome local.
        // Ex.: outcome=2 (jackpot) mas evento fora do horário → servidor nega, mostra loseSprite.
        if (PrizeManager.Instance == null)
        {
            // Failsafe: sem API, cai no outcome local.
            OpenResultPanel(outcome > 0);
            return;
        }

        PrizeManager.Instance.OnPrizeReady.RemoveAllListeners();
        PrizeManager.Instance.OnNoPrize.RemoveAllListeners();

        // Vitória: só abre a tela quando a imagem do prêmio já está pronta
        // (ou já caiu no fallback, em caso de erro/timeout no download).
        PrizeManager.Instance.OnPrizeReady.AddListener(_ => OpenResultPanel(true));

        // Derrota / sem prêmio: não depende de imagem, abre imediatamente.
        PrizeManager.Instance.OnNoPrize.AddListener(reason =>
        {
            Debug.Log($"[Jackpot] Sem prêmio. Motivo: {reason}");
            OpenResultPanel(false);
        });

        PrizeManager.LastGameDurationSeconds = Time.time - roundStartTime;
        PrizeManager.Instance.AwardPrize(discreteOutcome: outcome);
    }

    // Abre o painel de resultado com tudo já pronto (imagem, sprite win/lose, confete).
    private void OpenResultPanel(bool win)
    {
        if (resultPanel != null) resultPanel.SetActive(true);
        ApplyResultVisual(win);
        SetButtonEnabled(true);     // libera o "CONTINUAR"
        UpdateHintText();
    }

    private void ApplyResultVisual(bool win)
    {
        if (resultImage != null) resultImage.sprite = win ? winSprite : loseSprite;
        if (win) confettiSystem?.PlayConfetti();

        // Win/loss compartilham o mesmo panel — esconde nome/imagem do brinde quando perde.
        PrizeManager.Instance?.SetPrizeUIVisible(win);
    }

    private void ResetGame()
    {
        if (resultPanel != null)
            resultPanel.SetActive(false);

        confettiSystem?.StopConfetti();
        StartShine();

        state = GameState.Idle;
        UpdateHintText();

        // Renova preview pra próxima rodada (servidor pode rebalancear o tier)
        RefreshPreview();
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
