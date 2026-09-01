using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class StartBodyPartChoice : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    public enum ClickAction
    {
        None,
        LoadScene,
        ShowOptionPanel,
        ShowRoadPanel,
        ShowQuitPanel
    }

    StartBodyPartSelector owner;
    RectTransform rectTransform;
    Graphic graphic;
    Vector2 homePosition;
    Vector2 selectedPosition;
    Color normalColor = Color.white;
    Color hoverColor;
    ClickAction action;
    Coroutine moveRoutine;
    float moveDuration;
    bool configured;
    bool selected;
    bool isMoving;
    const float OutwardReactionDistance = 26f;
    const float InwardReactionDistance = 22f;
    const float AttachSlimeTriggerT = 0.82f;

    public void Configure(
        StartBodyPartSelector owner,
        Vector2 selectedPosition,
        ClickAction action,
        Color hoverColor,
        float moveDuration)
    {
        this.owner = owner;
        this.selectedPosition = selectedPosition;
        this.action = action;
        this.hoverColor = hoverColor;
        this.moveDuration = Mathf.Max(0.01f, moveDuration);

        rectTransform = GetComponent<RectTransform>();
        graphic = GetComponent<Graphic>();
        if (rectTransform != null)
            homePosition = rectTransform.anchoredPosition;

        if (graphic != null)
        {
            normalColor = graphic.color;
            normalColor.a = 1f;
        }

        configured = true;
        selected = false;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!configured || graphic == null || selected)
            return;

        graphic.color = VisibleColor(hoverColor);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (!configured || graphic == null || selected)
            return;

        graphic.color = VisibleColor(normalColor);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (!configured || rectTransform == null || selected || isMoving)
            return;

        if (owner != null && owner.TryHandleChoiceImmediately(this, action))
            return;

        selected = true;
        if (graphic != null)
            graphic.color = VisibleColor(normalColor);

        if (action == ClickAction.LoadScene)
        {
            owner.HandleChoiceComplete(this, action);
            return;
        }

        MoveToSelected(() => owner.HandleChoiceComplete(this, action));
    }

    public void ReturnHome()
    {
        ReturnHome(null);
    }

    public void ReturnHome(System.Action onComplete)
    {
        selected = false;
        if (graphic != null)
            graphic.color = VisibleColor(normalColor);

        if (moveRoutine != null)
        {
            StopCoroutine(moveRoutine);
            moveRoutine = null;
        }

        if (rectTransform == null)
        {
            onComplete?.Invoke();
            return;
        }

        isMoving = true;
        moveRoutine = StartCoroutine(ReturnRoutine(onComplete));
    }

    public void RejectAndReturnHome(Color rejectColor, float shakeDuration, float shakeDistance, System.Action onComplete)
    {
        if (moveRoutine != null)
            StopCoroutine(moveRoutine);

        if (rectTransform == null)
        {
            ReturnHome(onComplete);
            return;
        }

        isMoving = true;
        moveRoutine = StartCoroutine(RejectRoutine(rejectColor, shakeDuration, shakeDistance, true, onComplete));
    }

    public void RejectInPlace(Color rejectColor, float shakeDuration, float shakeDistance, System.Action onComplete)
    {
        if (moveRoutine != null)
            StopCoroutine(moveRoutine);

        if (rectTransform == null)
        {
            onComplete?.Invoke();
            return;
        }

        isMoving = true;
        moveRoutine = StartCoroutine(RejectRoutine(rejectColor, shakeDuration, shakeDistance, false, onComplete));
    }

    public void AttachToBody(System.Action onComplete)
    {
        if (!configured || rectTransform == null)
        {
            onComplete?.Invoke();
            return;
        }

        selected = true;
        if (graphic != null)
            graphic.color = VisibleColor(normalColor);

        MoveToSelected(onComplete);
    }

    public void SetInputEnabled(bool enabled)
    {
        if (graphic != null)
            graphic.raycastTarget = enabled;
    }

    void MoveToSelected(System.Action onComplete)
    {
        if (moveRoutine != null)
            StopCoroutine(moveRoutine);

        isMoving = true;
        moveRoutine = StartCoroutine(AttachRoutine(onComplete));
    }

    IEnumerator AttachRoutine(System.Action onComplete)
    {
        Vector2 outwardDirection = homePosition.sqrMagnitude > 0.01f ? homePosition.normalized : Vector2.up;
        Vector2 reactionPosition = homePosition + outwardDirection * OutwardReactionDistance;
        float reactionDuration = moveDuration * 0.32f;
        float attachDuration = moveDuration * 0.68f;

        yield return MoveSegment(rectTransform.anchoredPosition, reactionPosition, reactionDuration);
        yield return MoveSegment(rectTransform.anchoredPosition, selectedPosition, attachDuration, () =>
        {
            if (owner != null)
                owner.PlayBodyPartSlimeSound();
        }, AttachSlimeTriggerT);

        rectTransform.anchoredPosition = selectedPosition;
        moveRoutine = null;
        isMoving = false;
        onComplete?.Invoke();
    }

    IEnumerator MoveRoutine(Vector2 destination, float duration, System.Action onComplete)
    {
        Vector2 start = rectTransform.anchoredPosition;
        yield return MoveSegment(start, destination, duration);

        rectTransform.anchoredPosition = destination;
        moveRoutine = null;
        isMoving = false;
        onComplete?.Invoke();
    }

    IEnumerator ReturnRoutine(System.Action onComplete)
    {
        if (owner != null)
            owner.PlayBodyPartSlimeSound();

        Vector2 inwardDirection = (selectedPosition - homePosition).sqrMagnitude > 0.01f
            ? (selectedPosition - homePosition).normalized
            : Vector2.zero;
        Vector2 reactionPosition = rectTransform.anchoredPosition + inwardDirection * InwardReactionDistance;
        float reactionDuration = moveDuration * 0.28f;
        float returnDuration = moveDuration * 0.72f;

        yield return MoveSegment(rectTransform.anchoredPosition, reactionPosition, reactionDuration);
        yield return MoveSegment(rectTransform.anchoredPosition, homePosition, returnDuration);

        rectTransform.anchoredPosition = homePosition;
        moveRoutine = null;
        isMoving = false;
        onComplete?.Invoke();
    }

    IEnumerator RejectRoutine(Color rejectColor, float duration, float distance, bool returnHome, System.Action onComplete)
    {
        Vector2 basePosition = rectTransform.anchoredPosition;
        Color baseColor = VisibleColor(normalColor);
        float elapsed = 0f;
        duration = Mathf.Max(0.05f, duration);

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float damp = 1f - t;
            float offset = Mathf.Sin(t * Mathf.PI * 8f) * distance * damp;
            float flash = Mathf.Sin(t * Mathf.PI);
            rectTransform.anchoredPosition = basePosition + Vector2.right * offset;

            if (graphic != null)
                graphic.color = Color.Lerp(baseColor, rejectColor, flash);

            yield return null;
        }

        rectTransform.anchoredPosition = basePosition;
        if (graphic != null)
            graphic.color = baseColor;

        moveRoutine = null;
        isMoving = false;
        if (returnHome)
        {
            ReturnHome(onComplete);
        }
        else
        {
            selected = false;
            onComplete?.Invoke();
        }
    }

    IEnumerator MoveSegment(Vector2 start, Vector2 destination, float duration, System.Action trigger = null, float triggerT = 1f)
    {
        isMoving = true;
        float elapsed = 0f;
        duration = Mathf.Max(0.01f, duration);
        bool triggered = trigger == null;
        triggerT = Mathf.Clamp01(triggerT);

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            t = t * t * (3f - 2f * t);
            rectTransform.anchoredPosition = Vector2.LerpUnclamped(start, destination, t);

            if (!triggered && t >= triggerT)
            {
                triggered = true;
                trigger?.Invoke();
            }

            if (t >= 1f)
                break;

            yield return null;
        }

        if (!triggered)
            trigger?.Invoke();

        rectTransform.anchoredPosition = destination;
    }

    Color VisibleColor(Color color)
    {
        if (color.a <= 0.01f)
            color.a = 1f;

        return color;
    }
}
