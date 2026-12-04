using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;
using System.Collections;

public class OrientationChange : MonoBehaviour
{
    // Aladdin's Treasure has two layouts (owner, 2026-12-04). A screen wider than it is tall gets the
    // landscape one (LandScapeObj, the 1920 x 1080 canvas); any other screen — a phone held upright, a
    // tall desktop window — gets the portrait one (PortraitObj and PortraitIMG, a 1080 x 1920 canvas,
    // the slot machine scaled down to fit the width). Nothing rotates. The background's base / free-games
    // sprite is FreeGameView's: it keeps both background Images on the right sprite, and this only
    // decides which of the two is showing.
    [Header("References")]
    [SerializeField] private CanvasScaler CanvasScaler;
    [Tooltip("MainCanvas/BG — the root everything visible sits under. Its Mask clips to its rect, so it is resized to the layout's canvas size (1920 x 1080 or 1080 x 1920).")]
    [SerializeField] private RectTransform uiRoot;
    [Tooltip("MainCanvas/BG/LandScapeObj — the landscape bottom bar, settings and autoplay panels. On in landscape only.")]
    [SerializeField] private GameObject landscapeObject;
    [Tooltip("MainCanvas/BG/PortraitObj — the portrait bottom bar, settings and autoplay panels, jackpots. On in portrait only.")]
    [SerializeField] private GameObject portraitObject;
    [Tooltip("MainCanvas/BG/PortraitIMG — the portrait background, drawn over the root's landscape one. On in portrait only.")]
    [SerializeField] private GameObject portraitBackground;
    [Tooltip("MainCanvas/BG/SlotBG — the slot machine with the free games' panels and popups. Moved and scaled for portrait; landscape puts back where the scene has it.")]
    [SerializeField] private RectTransform slotRoot;
    [Tooltip("MainCanvas/BG/SlotBG/FreeGames/FreeGamesTransition — the free games' full-screen transition. Sized and centred on the screen for portrait; landscape puts back the scene's own rect.")]
    [SerializeField] private RectTransform freeGamesTransition;

    [Header("Portrait layout")]
    [Tooltip("The slot machine's (SlotBG's) position in portrait.")]
    [SerializeField] private Vector2 portraitSlotPosition = new Vector2(0f, -60f);
    [Tooltip("The slot machine's (SlotBG's) scale in portrait — the 1350-wide machine has to fit the 1080-wide canvas.")]
    [SerializeField] private float portraitSlotScale = 0.78f;
    [Tooltip("The free games' transition's size on screen in portrait, in canvas units, centred on the screen — 3413 x 1920 is the 16:9 clip filling the 1920 height. Applied whatever SlotBG's portrait scale and position are.")]
    [SerializeField] private Vector2 portraitTransitionSize = new Vector2(3413f, 1920f);

    [Header("Transition")]
    [SerializeField] private float transitionDuration = 0.2f;
    [SerializeField] private float waitForRotation = 0.2f;

    // The landscape values, read off the scene at Awake: the canvas's reference resolution, the root's
    // size, the slot's position and scale. Portrait's canvas and root are the same with the sides swapped.
    private Vector2 landscapeResolution;
    private Vector2 landscapeRootSize;
    private Vector2 landscapeSlotPosition;
    private Vector3 landscapeSlotScale;
    private Vector2 landscapeTransitionAnchorMin;
    private Vector2 landscapeTransitionAnchorMax;
    private Vector2 landscapeTransitionPosition;
    private Vector2 landscapeTransitionSize;

    private Tween matchTween;
    private Coroutine rotationRoutine;
    private bool layoutApplied;
    private bool portrait;

    // Last size the layout was applied for. Update polls against these — SwitchDisplay only fires when
    // the host page reports a resize, so without the poll nothing would respond to a phone turning, or
    // a window changing shape, after load.
    private int lastWidth = 0;
    private int lastHeight = 0;

    private void Awake()
    {
        landscapeResolution = CanvasScaler != null ? CanvasScaler.referenceResolution : new Vector2(1920f, 1080f);
        landscapeRootSize = uiRoot != null ? uiRoot.sizeDelta : landscapeResolution;
        if (slotRoot != null)
        {
            landscapeSlotPosition = slotRoot.anchoredPosition;
            landscapeSlotScale = slotRoot.localScale;
        }
        if (freeGamesTransition != null)
        {
            landscapeTransitionAnchorMin = freeGamesTransition.anchorMin;
            landscapeTransitionAnchorMax = freeGamesTransition.anchorMax;
            landscapeTransitionPosition = freeGamesTransition.anchoredPosition;
            landscapeTransitionSize = freeGamesTransition.sizeDelta;
        }

        // At once, not animated: a phone that starts upright must not be seen switching as the game loads.
        ApplyLayout(Screen.width, Screen.height, instant: true);
    }

    // The host page's resize report, "width,height" (sent by SendMessage).
    private void SwitchDisplay(string dimensions)
    {
        if (rotationRoutine != null) StopCoroutine(rotationRoutine);
        rotationRoutine = StartCoroutine(RotationCoroutine(dimensions));
    }

    private IEnumerator RotationCoroutine(string dimensions)
    {
        yield return new WaitForSecondsRealtime(waitForRotation);

        string[] parts = dimensions.Split(',');
        if (parts.Length == 2
            && int.TryParse(parts[0], out int w)
            && int.TryParse(parts[1], out int h)
            && w > 0 && h > 0)
        {
            ApplyLayout(w, h, instant: false);
        }
        else
        {
            Debug.LogWarning("[OrientationChange] Invalid dimensions: " + dimensions);
        }
    }

    // The one place the layout is decided. A change of layout snaps (the panels can't fade between the
    // two); a resize within the same layout eases the canvas's fit as before.
    private void ApplyLayout(int screenW, int screenH, bool instant)
    {
        lastWidth = screenW;
        lastHeight = screenH;

        bool wantPortrait = screenW <= screenH;
        bool layoutChanges = !layoutApplied || wantPortrait != portrait;
        portrait = wantPortrait;
        layoutApplied = true;

        if (layoutChanges) ApplyPanels();
        ApplyMatch(screenW, screenH, instant || layoutChanges);
    }

    // The layout's objects: which bar and background show, the canvas and root size, the slot's place.
    private void ApplyPanels()
    {
        if (landscapeObject != null) landscapeObject.SetActive(!portrait);
        if (portraitObject != null) portraitObject.SetActive(portrait);
        if (portraitBackground != null) portraitBackground.SetActive(portrait);

        if (CanvasScaler != null) CanvasScaler.referenceResolution = CurrentResolution();
        if (uiRoot != null) uiRoot.sizeDelta = portrait ? new Vector2(landscapeRootSize.y, landscapeRootSize.x) : landscapeRootSize;

        if (slotRoot != null)
        {
            slotRoot.anchoredPosition = portrait ? portraitSlotPosition : landscapeSlotPosition;
            slotRoot.localScale = portrait ? Vector3.one * portraitSlotScale : landscapeSlotScale;
        }

        // After the slot: the transition sits under SlotBG, so its portrait rect depends on where
        // SlotBG has just been put.
        ApplyTransitionRect();
    }

    // The free games' transition. Landscape: the scene's own rect. Portrait: centred on the screen at
    // portraitTransitionSize — its local size undoes the scale between it and the root (SlotBG's
    // portrait scale), and it is placed on the root's centre, not SlotBG's.
    private void ApplyTransitionRect()
    {
        if (freeGamesTransition == null) return;

        if (!portrait)
        {
            freeGamesTransition.anchorMin = landscapeTransitionAnchorMin;
            freeGamesTransition.anchorMax = landscapeTransitionAnchorMax;
            freeGamesTransition.anchoredPosition = landscapeTransitionPosition;
            freeGamesTransition.sizeDelta = landscapeTransitionSize;
            return;
        }

        Vector2 centre = new Vector2(0.5f, 0.5f);
        freeGamesTransition.anchorMin = centre;
        freeGamesTransition.anchorMax = centre;

        Transform parent = freeGamesTransition.parent;
        float scale = 1f;
        if (uiRoot != null && parent != null && uiRoot.lossyScale.x != 0f)
            scale = parent.lossyScale.x / uiRoot.lossyScale.x;
        freeGamesTransition.sizeDelta = scale != 0f ? portraitTransitionSize / scale : portraitTransitionSize;

        if (uiRoot != null)
        {
            Vector3 rootCentre = uiRoot.TransformPoint(uiRoot.rect.center);
            freeGamesTransition.position = new Vector3(rootCentre.x, rootCentre.y, freeGamesTransition.position.z);
        }
    }

    private Vector2 CurrentResolution()
    {
        return portrait ? new Vector2(landscapeResolution.y, landscapeResolution.x) : landscapeResolution;
    }

    // The CanvasScaler's match, chosen so the whole canvas fits inside the screen (letterboxed).
    private void ApplyMatch(int screenW, int screenH, bool instant)
    {
        if (CanvasScaler == null) return;

        Vector2 reference = CurrentResolution();
        if (reference.x <= 0f || reference.y <= 0f) return;

        float widthScale = screenW / reference.x;
        float heightScale = screenH / reference.y;

        // The scaler's scale is widthScale^(1 - match) x heightScale^match; solved for the fit.
        float targetMatch;
        if (Mathf.Abs(heightScale - widthScale) < 0.0001f)
        {
            targetMatch = 0.5f;
        }
        else
        {
            float targetScale = Mathf.Min(widthScale, heightScale);
            float logRatio = Mathf.Log(heightScale / widthScale);
            targetMatch = Mathf.Clamp01(Mathf.Log(targetScale / widthScale) / logRatio);
        }

        if (matchTween != null && matchTween.IsActive()) matchTween.Kill();
        matchTween = null;

        if (instant)
        {
            CanvasScaler.matchWidthOrHeight = targetMatch;
            return;
        }

        matchTween = DOTween
          .To(
            () => CanvasScaler.matchWidthOrHeight,
            x => CanvasScaler.matchWidthOrHeight = x,
            targetMatch,
            transitionDuration)
          .SetEase(Ease.InOutQuad);
    }

    private void Update()
    {
        if (Screen.width != lastWidth || Screen.height != lastHeight)
        {
            ApplyLayout(Screen.width, Screen.height, instant: false);
        }

#if UNITY_EDITOR
        if (Input.GetKeyDown(KeyCode.Space))
            SwitchDisplay($"{Screen.width},{Screen.height}");
#endif
    }
}
