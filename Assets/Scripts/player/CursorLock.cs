using System.Runtime.InteropServices;
using UnityEngine;

/// <summary>
/// Locks the cursor; the Web player uses the browser pointer lock plugin.
/// </summary>
/// <remarks>Written by Claude Code; conversation transcript: <c>llm/transcripts/transcript_2026-11-03_09-17_947466ec-4ff3-4e0f-ba6e-e16d37978d59.md</c>.</remarks>
public static class CursorLock
{
#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] private static extern void PointerLock_SetArmed(int armed);
    [DllImport("__Internal")] private static extern int PointerLock_IsLocked();

    // The plugin requests the lock on the next click on the canvas.
    public static void Capture() => PointerLock_SetArmed(1);

    public static void Release() => PointerLock_SetArmed(0);

    public static bool IsLocked => PointerLock_IsLocked() != 0;
#else
    public static void Capture()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    public static void Release()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public static bool IsLocked => Cursor.lockState == CursorLockMode.Locked;
#endif
}
