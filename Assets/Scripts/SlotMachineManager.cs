using System.Collections;
using System.Collections.Generic;
using System.Linq;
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

    [Header("Reels x discreteValue")]
    [Tooltip("Índice do símbolo 'premiado' nos reels. O discreteValue vindo do servidor define " +
             "QUANTOS reels param nesse índice: dv=0 → nenhum, dv=1 → 1, dv=2 → 2, dv=3 → os 3 (jackpot).")]
    public int winningItemIndex = 0;

    [Header("Cores do botão")]
    public Color colorNormal = new Color(0.85f, 0.05f, 0.05f);
    public Color colorDisabled = new Color(0.85f, 0.05f, 0.05f);

    private enum GameState { Idle, AllSpinning, Reel1Stopped, Reel2Stopped, ShowResult }
    private GameState state = GameState.Idle;

    private int outcome;                                         // discreteValue da rodada (qtd de símbolos premiados)
    private int targetReel1, targetReel2, targetReel3;
    private bool previewReady;                                   // bloqueia spin até preview chegar do servidor
    private bool roundBlocked;                                   // true quando não há rodada premiável (dia bloqueado / sem faixa elegível)
    private float roundStartTime;

    // gameType usado nas chamadas de preview/complete.
    private const PrizeManager.GameTypeOption GameType = PrizeManager.GameTypeOption.JACKPOT_ROSACEA;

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

        PrizeManager.Instance.gameType = GameType;
        PrizeManager.Instance.FetchPreview(p =>
        {
            previewReady = true;
            roundBlocked = !IsRoundAwardable(p);

            // Bloqueado (dia encerrado / sem faixa elegível) → não libera o giro.
            SetButtonEnabled(!roundBlocked);
            UpdateHintText();

            if (roundBlocked)
                Debug.LogWarning("[Jackpot] Rodada NÃO premiável (bloqueado/sem faixa elegível). Giro desabilitado — não envia complete.");
            else if (p != null)
                Debug.Log($"[Jackpot] Preview OK: alvo={TargetTier(p)?.tierLabel} dv={TargetDiscreteValue(p)} tiers={(p.tiers != null ? p.tiers.Count : 0)}");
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

        // Rodada bloqueada (dia encerrado / sem faixa elegível) → não gira nem chama complete.
        if (roundBlocked)
        {
            Debug.LogWarning("[Jackpot] Giro ignorado: rodada não premiável.");
            return;
        }

        roundStartTime = Time.time;

        // Decide o discreteValue da rodada ANTES de girar, pra os reels casarem com o prêmio.
        //  - Online: vem do preview (servidor decide a faixa-alvo da rodada).
        //  - Offline: escolhe a faixa pelo estoque do preview cacheado, preferindo discreteValue 0.
        outcome = DecideDiscreteValue();

        // Aplica nos reels: 'outcome' reels param no item premiado; os demais em itens diferentes.
        SetReelTargetsForDiscrete(outcome);

        reel1?.StartSpinning();
        reel2?.StartSpinning();
        reel3?.StartSpinning();
        state = GameState.AllSpinning;
        UpdateHintText();
    }

    // ── Decisão do discreteValue (entrega de brindes) ─────────────────────────

    // Máximo de símbolos premiados possíveis = nº de reels (3).
    private const int ReelCount = 3;

    private int DecideDiscreteValue()
    {
        PreviewData preview = ApiController.Instance != null
            ? ApiController.Instance.GetCachedPreview(GameType.ToString())
            : null;

        bool online = ApiController.Instance != null && ApiController.Instance.IsOnline;

        // Online: usa o discreteValue da FAIXA marcada isTargetThisRound — NÃO o data.discreteValue,
        // que pode vir null e ser convertido pra 0 pelo JsonUtility (rodada bloqueada → 0 fantasma).
        if (online && preview != null)
        {
            int dv = TargetDiscreteValue(preview);
            if (dv >= 0) return Mathf.Clamp(dv, 0, ReelCount);
            // sem alvo válido online (não deveria chegar aqui pois o giro fica bloqueado)
        }

        // Offline: escolhe pela disponibilidade de estoque, preferindo discreteValue 0.
        return ChooseOfflineDiscreteValue(preview);
    }

    // Faixa-alvo da rodada (a marcada isTargetThisRound). Null se não houver alvo.
    private static PreviewTier TargetTier(PreviewData preview)
    {
        if (preview?.tiers == null) return null;
        return preview.tiers.FirstOrDefault(t => t != null && t.isTargetThisRound);
    }

    // discreteValue da faixa-alvo, ou -1 se não houver alvo definido nesta rodada.
    private static int TargetDiscreteValue(PreviewData preview)
    {
        var target = TargetTier(preview);
        if (target?.calibration == null) return -1;
        return target.calibration.discreteValue;
    }

    // Há prêmio possível nesta rodada? Bloqueado quando o período está bloqueado
    // ou quando nenhuma faixa está elegível com brinde no pool (dia encerrado / sem estoque).
    private bool IsRoundAwardable(PreviewData preview)
    {
        if (preview == null) return false;
        if (preview.period != null && preview.period.blocked) return false;
        if (preview.tiers == null || preview.tiers.Count == 0) return false;

        return preview.tiers.Any(t =>
            t != null && t.eligible && t.poolGifts != null && t.poolGifts.Count > 0);
    }

    // Regra offline: sempre tende ao discreteValue 0; se a faixa 0 estiver sem estoque,
    // usa a primeira faixa (por sortOrder) que ainda tenha brinde disponível.
    private int ChooseOfflineDiscreteValue(PreviewData preview)
    {
        if (preview?.tiers == null || preview.tiers.Count == 0)
            return 0; // sem dados de preview, assume a faixa base

        if (TierHasStock(preview, 0))
            return 0;

        foreach (var tier in preview.tiers.OrderBy(t => t.sortOrder))
        {
            if (tier.calibration == null) continue;
            if (TierHasAnyStock(tier))
                return Mathf.Clamp(tier.calibration.discreteValue, 0, ReelCount);
        }

        return 0;
    }

    private static bool TierHasStock(PreviewData preview, int discreteValue)
    {
        var tier = preview.tiers.FirstOrDefault(
            t => t.calibration != null && t.calibration.discreteValue == discreteValue);
        return TierHasAnyStock(tier);
    }

    private static bool TierHasAnyStock(PreviewTier tier)
    {
        if (tier?.poolGifts == null) return false;
        foreach (var g in tier.poolGifts)
            if (g != null && g.remainingStock > 0) return true;
        return false;
    }

    // ── Mapeia discreteValue → posição dos reels ──────────────────────────────

    // 'k' reels param no item premiado (winningItemIndex); os outros em itens diferentes.
    private void SetReelTargetsForDiscrete(int k)
    {
        k = Mathf.Clamp(k, 0, ReelCount);

        // Sorteia QUAIS reels mostram o item premiado.
        var idx = new List<int> { 0, 1, 2 };
        Shuffle(idx);

        bool[] showWin = new bool[ReelCount];
        for (int i = 0; i < k; i++) showWin[idx[i]] = true;

        targetReel1 = showWin[0] ? winningItemIndex : RandomNonWinning(reel1);
        targetReel2 = showWin[1] ? winningItemIndex : RandomNonWinning(reel2);
        targetReel3 = showWin[2] ? winningItemIndex : RandomNonWinning(reel3);
    }

    // Índice aleatório de item que NÃO seja o premiado (pra não contar como símbolo premiado).
    private int RandomNonWinning(SlotReel reel)
    {
        int c = reel != null ? reel.items.Count : 0;
        if (c <= 1) return 0;

        int i;
        do { i = Random.Range(0, c); } while (i == winningItemIndex);
        return i;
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

        // Quem decide win/lose visual é o servidor — não o discreteValue local.
        // Toda faixa (inclusive discreteValue 0) é um prêmio; a derrota só vem do servidor
        // (período bloqueado / sem estoque / cap atingido).
        if (PrizeManager.Instance == null)
        {
            // Failsafe: sem API (cena de teste), não há como confirmar prêmio → trata como vitória.
            OpenResultPanel(true);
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

        // Quando bloqueado e parado (Idle), avisa que não há prêmio disponível.
        if (roundBlocked && state == GameState.Idle)
        {
            buttonHintText.text = "PRÊMIOS INDISPONÍVEIS NO MOMENTO";
            return;
        }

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
