using UnityEngine;
using UnityEngine.UI;

//
// Simple screen-center crosshair. Attach to any GameObject (GameManager is a
//good home — same place as your other persistent bits). It finds or creates
// a Canvas and draws the crosshair itself; nothing to place by hand.
//
// Auto-hides whenever SkillUI or Dialogue is open, and reappears on close.
// Dot style = one square; Cross style = four bars with a gap in the middle.
//
public class Crosshair : MonoBehaviour
{
    public enum Style { Dot, Cross }

    [Header("Look")]
    public Style style = Style.Cross;
    [Range(2f, 20f)] public float size = 4f;          // dot size / cross arm length
    [Range(1f, 8f)]  public float thickness = 2f;      // bar thickness
    [Range(0f, 12f)] public float gap = 6f;            // empty centre for Cross style
    public Color color = new Color(1f, 1f, 1f, 0.85f);

    private RectTransform root;
    private Image dot;
    private Image up, down, left, right;

    void Start()
    {
        // Find existing canvas, or make one (overlay so it draws above everything)
        Canvas canvas = FindFirstObjectByType<Canvas>();
        if (canvas == null)
        {
            var cgo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas = cgo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        }

        root = new GameObject("Crosshair", typeof(RectTransform)).GetComponent<RectTransform>();
        root.SetParent(canvas.transform, false);
        root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);   // dead centre
        root.anchoredPosition = Vector2.zero;
        root.sizeDelta = Vector2.zero;

        dot = MakePart("Dot");
        up = MakePart("Up"); down = MakePart("Down");
        left = MakePart("Left"); right = MakePart("Right");

        Apply();
    }

    Image MakePart(string name)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(root, false);
        var img = go.AddComponent<Image>();
        img.raycastTarget = false;          // never blocks UI clicks
        return img;
    }

    void Apply()
    {
        if (root == null) return;

        bool isDot = style == Style.Dot;

        // --- centre dot ---
        dot.gameObject.SetActive(true);
        SetRect(dot.rectTransform, new Vector2(0, 0),
                isDot ? new Vector2(size, size) : new Vector2(thickness, thickness));

        // --- arms (cross style only) ---
        up.gameObject.SetActive(!isDot); down.gameObject.SetActive(!isDot);
        left.gameObject.SetActive(!isDot); right.gameObject.SetActive(!isDot);

        if (!isDot)
        {
            float armLen = size;
            float total = gap + armLen;

            SetRect(up.rectTransform,    new Vector2(0,  total), new Vector2(thickness, armLen));   // top
            SetRect(down.rectTransform,  new Vector2(0, -total), new Vector2(thickness, armLen));    // bottom
            SetRect(right.rectTransform, new Vector2( total, 0), new Vector2(armLen, thickness));    // right
            SetRect(left.rectTransform,  new Vector2(-total, 0), new Vector2(armLen, thickness));    // left
        }

        Colorize(dot); Colorize(up); Colorize(down); Colorize(left); Colorize(right);
    }

    void SetRect(RectTransform rt, Vector2 pos, Vector2 dims)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = dims;
    }

    void Colorize(Image img)
    {
        if (img != null) img.color = color;
    }

    void LateUpdate()
    {
        if (root == null) return;

        // Hide whenever a menu is up — cursor is unlocked, crosshair is meaningless
        bool menuOpen = SkillUI.IsOpen || DialogueUI.IsOpen;
        root.gameObject.SetActive(!menuOpen);
    }

    #if UNITY_EDITOR
    // Live-preview sliders in edit mode too
    void OnValidate()
    {
        if (!Application.isPlaying) Apply();
    }
    #endif
}
