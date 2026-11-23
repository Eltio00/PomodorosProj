using TMPro;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UI;

public class ChatBubble : MonoBehaviour
{
    private RectTransform wrapperLayout;
    private TMP_Text messageText;

    [SerializeField] private RectTransform rootBubble;
    private RectTransform chatContent;

    private PoikiManager poiki;

    void Awake()
    {
        messageText = GetComponentInChildren<TMP_Text>();
        wrapperLayout = this.transform.GetChild(0).GetComponent<RectTransform>();
        chatContent = transform.parent.GetComponent<RectTransform>();
        poiki = GameObject.Find("TemaManager").GetComponent<PoikiManager>();
    }

    public void Setup(string text, bool isUser)
    {
        messageText.text = text;
        messageText.alignment = isUser ? TextAlignmentOptions.Right : TextAlignmentOptions.Left;

        UpdateText();
    }

    public void AppendText(string chunk)
    {
        if (messageText.text.Contains("Poiki is thinking..."))
            messageText.text = "";
        messageText.text += chunk;
        UpdateText();
    }

    private void UpdateText()
    {
        float currentWidth = messageText.rectTransform.rect.width;

        Vector2 bestDim = messageText.GetPreferredValues(messageText.text, currentWidth, 0);

        float newHeight = bestDim.y;
        messageText.rectTransform.sizeDelta  = new Vector2(currentWidth, newHeight);
        Vector2 newRootSize = rootBubble.sizeDelta = new Vector2 (330f, newHeight);
        Debug.Log($"[Set Debug text] Chat Content size: {chatContent.rect.width} X {chatContent.rect.height}]");
    }

    public float GetHeight() { return rootBubble.rect.height; }
}