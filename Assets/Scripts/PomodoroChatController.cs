using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class PomodoroChatController : MonoBehaviour
{
    [SerializeField] private PoikiManager poikiManager;
    [SerializeField] private TMP_InputField inputField;
    [SerializeField] private Button sendButton;

    [Header("Chat UI")]
    [SerializeField] private GameObject poikiBubblePrefab;
    [SerializeField] private RectTransform chatContent;
    [SerializeField] private ScrollRect scrollRect;

    [Header("Notifications")]
    [SerializeField] private GameObject confirmClearNotesPanel;

    private string currentTeme = "General Study";
    private static List<char> currentText = new List<char>();
    private ChatBubble currentAssistantBubble = null;

    private string pdfFileType;
    private string txtFileType;
    private string docxFileType;
    private string mdFileType;

    private bool poikiIsAnswering = true;
    private bool isImporting = false; // blocks a second import while one is running

    private float contentHeight = 0f;

    void Start()
    {
        pdfFileType = NativeFilePicker.ConvertExtensionToFileType("pdf");
        txtFileType = NativeFilePicker.ConvertExtensionToFileType("txt");
        docxFileType = NativeFilePicker.ConvertExtensionToFileType("docx");
        mdFileType = NativeFilePicker.ConvertExtensionToFileType("md");

        if (confirmClearNotesPanel != null)
            confirmClearNotesPanel.SetActive(false);

        AddBubble("Ciao!\nIo sono poiki, il tuo assistente allo studio.\nCome posso aiutarti?", isUser: false);
    }

    void Update()
    {
        if (!poikiManager.IsReplyDone && currentAssistantBubble == null)
        {
            currentAssistantBubble = AddBubble("Poiki is thinking...", isUser: false);
        }

        if (currentText != null && currentText.Count > 0 && currentAssistantBubble != null)
        {
            char nextChar = currentText[0];
            currentAssistantBubble.AppendText(nextChar.ToString());
            currentText.RemoveAt(0);

            ScrollToBottom();
        }

        if (poikiManager.IsReplyDone && currentAssistantBubble != null &&
            (currentText == null || currentText.Count == 0))
        {
            currentAssistantBubble = null;
        }
    }

    public void OnClickSend()
    {
        if (!poikiManager.IsModelReady) return;

        string question = inputField.text;
        if (string.IsNullOrWhiteSpace(question)) return;

        AddBubble(question, isUser: true);

        inputField.text = "";
        poikiManager.AskTheModel(question, currentTeme);
    }

    private void ScrollToBottom()
    {
        Canvas.ForceUpdateCanvases();
        scrollRect.verticalNormalizedPosition = 0f;
    }

    private ChatBubble AddBubble(string text, bool isUser)
    {
        GameObject bubbleObj = Instantiate(poikiBubblePrefab, chatContent);
        ChatBubble bubble = bubbleObj.GetComponent<ChatBubble>();
        bubble.Setup(text, isUser);
        ScrollToBottom();
        return bubble;
    }

    public static void SetCurrentText(List<char> text) { currentText = text; }

    public void RestoreConversationHistory(List<ChatMessageData> savedConversation)
    {
        if (savedConversation == null) return;

        foreach (Transform child in chatContent)
            Destroy(child.gameObject);

        currentAssistantBubble = null;

        foreach (var msg in savedConversation)
            AddBubble(msg.content, isUser: msg.role == "user");
    }

    // ------------------------------------------------------------------
    // File import
    // ------------------------------------------------------------------

    private enum ImportStatus { Ok, Unsupported, Error, Garbage }

    private struct ImportResult
    {
        public ImportStatus status;
        public string text;     // already normalized, ready for the RAG
        public int rawLength;   // length of the extracted text before normalization
        public string error;
    }

    //Works only on Android and IOS 
    public void PickFile()
    {
        if (isImporting || NativeFilePicker.IsFilePickerBusy())
            return;

        UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);

        NativeFilePicker.PickFile((path) =>
        {
            if (path == null)
                return;

            if (poikiManager == null)
            {
                Debug.LogError("poikiManager not assigned in PomodoroChatController");
                return;
            }

            _ = ImportFileAsync(path);

        }, new string[] { pdfFileType, txtFileType, docxFileType, mdFileType });
    }

    private async Task ImportFileAsync(string path)
    {
        isImporting = true;
        ShowUserMessage("Sto leggendo il file...");

        try
        {
            // Heavy part (PdfPig, unzip, garbage check, normalization) off the main thread.
            // NOTE: nothing inside ExtractAndNormalize may touch the Unity API.
            ImportResult result = await Task.Run(() => ExtractAndNormalize(path));

            // From here on we are back on the main thread (Unity's synchronization context).
            switch (result.status)
            {
                case ImportStatus.Unsupported:
                    Debug.LogWarning($"Unrecognized file extension for path: {path}");
                    FileLogger.LogUnsupportedFormat(path);
                    ShowUserMessage("Unsupported file format.");
                    return;

                case ImportStatus.Error:
                    Debug.LogError($"Failed to extract text from '{path}': {result.error}");
                    FileLogger.LogError(path, result.error);
                    ShowUserMessage("Could not read this file. It may be corrupted or unsupported.");
                    return;

                case ImportStatus.Garbage:
                    Debug.LogWarning($"Extraction produced unreadable content for '{path}'.");
                    FileLogger.LogGarbage(path, result.rawLength);
                    ShowUserMessage("This file couldn't be read properly — it may be a scanned document or use an unsupported font. Try a text-based file instead.");
                    return;
            }

            Debug.Log($"File content extracted from {path} ({result.rawLength} chars).");
            FileLogger.LogSuccess(path, result.rawLength);

            bool added = await poikiManager.SaveNoteAsync(result.text, currentTeme);
            ShowUserMessage(added ? "File added to Poiki's notes." : "This file was already in the notes.");
        }
        catch (System.Exception e)
        {
            Debug.LogException(e);
            FileLogger.LogError(path, e.Message);
            ShowUserMessage("Something went wrong while importing the file.");
        }
        finally
        {
            isImporting = false;
        }
    }

    // Runs on a worker thread: no Unity API here (not even FileLogger,
    // which reads Application.persistentDataPath).
    private static ImportResult ExtractAndNormalize(string path)
    {
        try
        {
            string content;
            switch (Path.GetExtension(path).ToLowerInvariant())
            {
                case ".pdf":
                    content = FileConverter.ExtractFromPdf(path);
                    break;
                case ".txt":
                case ".md":
                    content = File.ReadAllText(path, Encoding.UTF8);
                    break;
                case ".docx":
                    content = FileConverter.ExtractFromDocx(path);
                    break;
                default:
                    return new ImportResult { status = ImportStatus.Unsupported };
            }

            if (FileConverter.LooksLikeGarbage(content))
                return new ImportResult { status = ImportStatus.Garbage, rawLength = content?.Length ?? 0 };

            return new ImportResult
            {
                status = ImportStatus.Ok,
                rawLength = content.Length,
                text = TextNormalizer.NormalizeForChunking(content)
            };
        }
        catch (System.Exception e)
        {
            return new ImportResult { status = ImportStatus.Error, error = e.Message };
        }
    }

    void ShowUserMessage(string message)
    {
        Debug.Log($"[User message] {message}");
    }

    public void OnClearChatButtonClicked()
    {
        poikiManager.ClearConversation();
        ClearChatUI();
    }

    private void ClearChatUI()
    {
        foreach (Transform child in chatContent)
            Destroy(child.gameObject);
    }

    public void OnClearNotesButtonClicked()
    {
        confirmClearNotesPanel.SetActive(true);
    }

    public void OnConfirmClearNotes()
    {
        poikiManager.ClearAllNotes();
        confirmClearNotesPanel.SetActive(false);
    }

    public void OnCancelClearNotes()
    {
        confirmClearNotesPanel.SetActive(false);
    }
}