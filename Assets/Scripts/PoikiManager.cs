using System.Collections.Generic;
using UnityEngine;
using LLMUnity;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.IO;
using System.Threading.Tasks;

public class PoikiManager : MonoBehaviour
{
    [SerializeField] public RAG rag;
    [SerializeField] public LLMAgent llmAgent;
    [SerializeField] private string text;
    [SerializeField] private SavingManager savingManager;
    private List<ChatMessageData> conversationHistory = new List<ChatMessageData>();

    [SerializeField] private PomodoroChatController pomodoroChatController;
    public bool IsModelReady = false;
    public bool IsReplyDone = true;

    private const string ChatHistoryFile = "poiki_chat_history.json";
    private const string RagDataFile = "poiki_notes_rag.zip";
    private const string NotesIndexFile = "poiki_notes_index.json";

    private Dictionary<string, HashSet<string>> notesIndex = new Dictionary<string, HashSet<string>>();

    // Dirty flags: on pause/quit we write only what actually changed.
    private bool historyDirty = false;
    private bool ragDirty = false;
    private bool indexDirty = false;

    async void Start()
    {
        // set the save path BEFORE calling SaveHistory/LoadHistory
        llmAgent.save = ChatHistoryFile;

        await LLM.WaitUntilModelSetup();

        await LoadPersistedData();
        LoadNotesIndex();

        Debug.Log("Poiki is ready: chat + embedding.");
        IsModelReady = true;
    }

    async Task LoadPersistedData()
    {
        try
        {
            await llmAgent.LoadHistory();
            Debug.Log("Chat history loaded.");
        }
        catch (System.Exception e)
        {
            Debug.Log("No previous chat history found: " + e.Message);
        }

        try
        {
            await rag.Load(RagDataFile);
            Debug.Log("RAG notes loaded.");
        }
        catch (System.Exception e)
        {
            Debug.Log("No previous RAG notes found: " + e.Message);
        }
    }

    // Saves only what changed since the last save.
    public void SavePersistedData()
    {
        if (!historyDirty && !ragDirty && !indexDirty)
            return;

        if (historyDirty)
        {
            _ = llmAgent.SaveHistory();
            historyDirty = false;
        }
        if (ragDirty)
        {
            rag.Save(RagDataFile);
            ragDirty = false;
        }
        if (indexDirty)
        {
            SaveNotesIndex();
            indexDirty = false;
        }
        Debug.Log("Poiki: pending data saved.");
    }

    // --- Notes index management (to avoid duplicates) ---

    string ComputeNoteHash(string noteText)
    {
        using (var md5 = MD5.Create())
        {
            byte[] hashBytes = md5.ComputeHash(Encoding.UTF8.GetBytes(noteText.Trim()));
            return System.Convert.ToBase64String(hashBytes);
        }
    }

    bool NoteAlreadyExists(string hash, string temaId)
    {
        return notesIndex.TryGetValue(temaId, out HashSet<string> hashesForTema)
               && hashesForTema.Contains(hash);
    }

    void RegisterNote(string hash, string temaId)
    {
        if (!notesIndex.ContainsKey(temaId))
            notesIndex[temaId] = new HashSet<string>();
        notesIndex[temaId].Add(hash);
    }

    [System.Serializable]
    private class NotesIndexEntry { public string temaId; public List<string> hashes; }

    [System.Serializable]
    private class NotesIndexWrapper { public List<NotesIndexEntry> entries; }

    // Writes to a temp file first, then swaps it in, so a kill mid-write
    // can't leave a truncated file behind.
    private static void WriteAllTextSafe(string path, string content)
    {
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, content);
        if (File.Exists(path)) File.Delete(path);
        File.Move(tmp, path);
    }

    void SaveNotesIndex()
    {
        var wrapper = new NotesIndexWrapper { entries = new List<NotesIndexEntry>() };
        foreach (var kvp in notesIndex)
            wrapper.entries.Add(new NotesIndexEntry { temaId = kvp.Key, hashes = kvp.Value.ToList() });

        string json = JsonUtility.ToJson(wrapper);
        string path = Path.Combine(Application.persistentDataPath, NotesIndexFile);
        WriteAllTextSafe(path, json);
    }

    void LoadNotesIndex()
    {
        string path = Path.Combine(Application.persistentDataPath, NotesIndexFile);
        string tmp = path + ".tmp";

        // Recovery: a crash between delete and move leaves only the temp file.
        if (!File.Exists(path) && File.Exists(tmp))
            File.Move(tmp, path);

        if (!File.Exists(path))
        {
            Debug.Log("No previous notes index found, starting empty.");
            return;
        }

        try
        {
            string json = File.ReadAllText(path);
            var wrapper = JsonUtility.FromJson<NotesIndexWrapper>(json);
            notesIndex = new Dictionary<string, HashSet<string>>();
            if (wrapper?.entries != null)
            {
                foreach (var entry in wrapper.entries)
                    notesIndex[entry.temaId] = new HashSet<string>(entry.hashes ?? new List<string>());
            }
            Debug.Log("Notes index loaded.");
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("Notes index unreadable, starting empty: " + e.Message);
            notesIndex = new Dictionary<string, HashSet<string>>();
        }
    }

    // --- Notes and chat ---

    // Kept for compatibility: normalizes off the main thread, then saves.
    public async void SaveNote(string noteText, string temaId)
    {
        string normalizedText = await Task.Run(() => TextNormalizer.NormalizeForChunking(noteText));
        await SaveNoteAsync(normalizedText, temaId);
    }

    // Expects text ALREADY normalized (the caller does it in the background).
    // Returns false if the note was a duplicate.
    public async Task<bool> SaveNoteAsync(string normalizedText, string temaId)
    {
        string hash = ComputeNoteHash(normalizedText);

        if (NoteAlreadyExists(hash, temaId))
        {
            Debug.Log($"Note already present in topic '{temaId}', skipping insertion.");
            return false;
        }

        Debug.Log($"[DEBUG] First 300 chars of normalized text: {normalizedText.Substring(0, Mathf.Min(300, normalizedText.Length))}");

        await rag.Add(normalizedText, temaId);
        RegisterNote(hash, temaId);
        ragDirty = true;
        indexDirty = true;
        Debug.Log($"Poiki has added the note to the topic '{temaId}'.");

        rag.Save(RagDataFile);
        SaveNotesIndex();
        ragDirty = false;
        indexDirty = false;
        return true;
    }

    public async void AskTheModel(string userQuery, string temaId)
    {
        conversationHistory.Add(new ChatMessageData { role = "user", content = userQuery });
        historyDirty = true;

        rag.ReturnChunks(true);
        (string[] chunkFound, float[] distances) = await rag.Search(userQuery, 10, temaId);

        Debug.Log($"Retrieved {chunkFound.Length} chunks for query '{userQuery}':");
        for (int i = 0; i < chunkFound.Length; i++)
            Debug.Log($"  [{i}] (distance: {distances[i]:F3}) {chunkFound[i]}");

        var context = new StringBuilder("Poiki has found some relevant notes:\n");
        IsReplyDone = false;
        foreach (string chunk in chunkFound)
            context.Append("- ").Append(chunk).Append('\n');

        string finalPrompt = $"{context}\nUser Query: {userQuery}";

        _ = llmAgent.Chat(finalPrompt, OnStreamingReply, OnReplyDone);
    }

    void OnStreamingReply(string partialText)
    {
        text = partialText;
    }

    void OnReplyDone()
    {
        IsReplyDone = true;
        PomodoroChatController.SetCurrentText(text.ToList());
        Debug.Log("Poiki answered.");

        conversationHistory.Add(new ChatMessageData { role = "assistant", content = text });

        _ = llmAgent.SaveHistory();
        historyDirty = false;
    }

    void OnApplicationQuit()
    {
        SavePersistedData();
    }

    void OnApplicationPause(bool pauseStatus)
    {
        if (pauseStatus)
            SavePersistedData(); // no-op when nothing changed
    }

    public List<ChatMessageData> GetConversationHistory()
    {
        return conversationHistory;
    }

    public void RestoreConversationHistory(List<ChatMessageData> savedConversation)
    {
        conversationHistory = savedConversation ?? new List<ChatMessageData>();
        pomodoroChatController.RestoreConversationHistory(conversationHistory);
    }

    public void ClearConversation()
    {
        conversationHistory.Clear();

        string chatHistoryPath = Path.Combine(Application.persistentDataPath, ChatHistoryFile);
        if (File.Exists(chatHistoryPath))
            File.Delete(chatHistoryPath);

        historyDirty = false;
        savingManager.SavePoikiConversation(conversationHistory);

        Debug.Log("Poiki conversation history cleared.");
    }

    public void ClearAllNotes()
    {
        rag.Clear();
        notesIndex.Clear();

        rag.Save(RagDataFile);
        string indexPath = Path.Combine(Application.persistentDataPath, NotesIndexFile);
        if (File.Exists(indexPath))
            File.Delete(indexPath);

        ragDirty = false;
        indexDirty = false;

        Debug.Log("All Poiki notes cleared (all topics).");
    }
}