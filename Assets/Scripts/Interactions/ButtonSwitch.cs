using UnityEngine;

/// <summary>
/// A small wall-mounted button that toggles a linked portcullis (or any other
/// script with SetState(bool)). Press E when standing nearby, optional click
/// sound, and the button itself depresses when activated for visual feedback.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class ButtonSwitch : Interactable
{
    [Header("Target")]
    [Tooltip("The portcullis (or any object with SetState(bool)) that this button controls")]
    public Portcullis targetPortcullis;

    // For compatibility if targeting a generic Monobehaviour with SetState
    public MonoBehaviour fallbackTarget;

    [Header("Audio")]
    public AudioClip clickSound;
    [Range(0f, 1f)] public float sfxVolume = 0.6f;

    [Header("Animation")]
    [Tooltip("How far the button depresses when pressed")]
    [Range(0f, 0.5f)] public float depressionDepth = 0.1f;
    [Tooltip("Duration of the press animation")]
    public float pressDuration = 0.1f;

    [Header("Toggle Mode")]
    [Tooltip("If true, pressing flips the state (open↔closed). If false, always raises the gate.")]
    public bool toggleMode = true;

    private Vector3 restingPos;
    private bool depressed;
    private float targetDepression;
    private float animProgress;
    private bool isPressing;

    void Awake()
    {
        // Capture resting position for the press animation
        restingPos = transform.localPosition;
        targetDepression = depressionDepth;
    }

    public override string InteractionPrompt => "Press Button";

    public override void OnInteract(GameObject interactor)
    {
        // --- Visual press animation ---
        if (!isPressing)
        {
            StartCoroutine(AnimatePress(true));
        }

        // --- Sound ---
        if (clickSound != null && SoundManager.Instance != null)
            SoundManager.Instance.PlaySFX(clickSound, transform.position, sfxVolume);

        // --- Toggle the portcullis ---
        if (targetPortcullis != null)
        {
            if (toggleMode)
            {
                // Flip the state
                targetPortcullis.SetState(!targetPortcullis.IsOpen);
            }
            else
            {
                // Always raise (open) the gate
                targetPortcullis.SetState(true);
            }
        }
        else if (fallbackTarget != null)
        {
            // Generic fallback: try to call SetState(bool) via reflection
            System.Reflection.MethodInfo method = fallbackTarget.GetType().GetMethod("SetState",
                                                                                     new System.Type[] { typeof(bool) });
            if (method != null)
            {
                if (toggleMode)
                {
                    method.Invoke(fallbackTarget, new object[] { !(bool)method.Invoke(fallbackTarget, new object[] { true }) });
                }
                else
                {
                    method.Invoke(fallbackTarget, new object[] { true });
                }
            }
        }

        // --- Reset depression after a short delay ---
        Invoke(nameof(ResetDepression), pressDuration);
    }

    private void ResetDepression()
    {
        StartCoroutine(AnimatePress(false));
    }

    /// <summary>Animates the button depression/release smoothly</summary>
    System.Collections.IEnumerator AnimatePress(bool press)
    {
        isPressing = true;
        targetDepression = press ? depressionDepth : 0f;
        animProgress = 0f;

        float elapsed = 0f;
        while (elapsed < pressDuration)
        {
            elapsed += Time.deltaTime;
            animProgress = Mathf.Clamp01(elapsed / pressDuration);
            float eased = Mathf.SmoothStep(0f, 1f, animProgress);
            transform.localPosition = new Vector3(restingPos.x,
                                                  restingPos.y + (press ? -1f : 1f) * eased * depressionDepth,
                                                  restingPos.z);
            yield return null;
        }

        transform.localPosition = new Vector3(restingPos.x,
                                              restingPos.y - (press ? 1f : 0f) * depressionDepth,
                                              restingPos.z);
        depressed = press;
        isPressing = false;
    }

    void Update()
    {
        // Smoothly interpolate towards target depression even if interrupted
        if (Mathf.Abs(transform.localPosition.y - (restingPos.y + (depressed ? -1f : 0f) * depressionDepth)) > 0.001f)
        {
            transform.localPosition = Vector3.Lerp(transform.localPosition,
                                                   new Vector3(restingPos.x,
                                                               restingPos.y + (depressed ? -1f : 0f) * depressionDepth,
                                                               restingPos.z),
                                                   10f * Time.deltaTime);
        }
    }
}
