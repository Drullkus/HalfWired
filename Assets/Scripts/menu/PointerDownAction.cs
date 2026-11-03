using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Runs the action on pointer-down, inside the browser's user gesture window.
/// </summary>
/// <remarks>Written by Claude Code; conversation transcript: <c>llm/transcripts/transcript_2026-11-03_09-17_947466ec-4ff3-4e0f-ba6e-e16d37978d59.md</c>.</remarks>
[RequireComponent(typeof(Selectable))]
public class PointerDownAction : MonoBehaviour, IPointerDownHandler, ISubmitHandler
{
    [SerializeField] private UnityEvent onPointerDown;

    private Selectable selectable;

    private void Awake() => selectable = GetComponent<Selectable>();

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;

        Run();
    }

    public void OnSubmit(BaseEventData eventData) => Run();

    private void Run()
    {
        if (!selectable.IsInteractable()) return;

        onPointerDown.Invoke();
    }
}
