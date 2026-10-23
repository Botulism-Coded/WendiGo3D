using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.InputSystem;

public class DialogueUI : MonoBehaviour
{
    public static DialogueUI Instance { get; private set; }
    public static bool IsOpen { get; private set; }

    [Header("UI References")]
    public GameObject panel;              // the DialoguePanel you build on the Canvas
    public Image portraitImage;           // the crow picture frame
    public TextMeshProUGUI dialogueText;  // the line being spoken

    public static event System.Action Advance;   // fired when E/Space pressed while open

    void Awake()
    {
        Instance = this;
        if (panel != null) panel.SetActive(false);
    }

    /// <summary>Show a portrait + line. CrowNPC subscribes to Advance to walk its lines.</summary>
    public void Show(Sprite portrait, string line)
    {
        IsOpen = true;
        if (panel != null) panel.SetActive(true);
        if (portraitImage != null) portraitImage.sprite = portrait;
        if (dialogueText != null) dialogueText.text = line;
    }

    public void Close()
    {
        IsOpen = false;
        if (panel != null) panel.SetActive(false);
    }

    void Update()
    {
        if (!IsOpen) return;
        var kb = Keyboard.current;
        if (kb == null) return;

        if (kb.eKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)
            Advance?.Invoke();
    }
}
