using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

[Serializable]
public class ChatMessageData
{
    public string role;
    public string content;
}

[Serializable]
public class ToDos
{
    public string toDosText;
    public bool isCompleted;
}

[Serializable]
public class Data
{
    public string saveId;
    public string saveName;
    public string savedAt;
    public string sceneName;

    public float time;
    public float pause;
    public float studyDuration;
    public float pauseDuration;
    public bool isStudyPhase;

    public int pomodoros;
    public List<ToDos> toDos = new List<ToDos>();
    public List<ChatMessageData> poikiConversation = new List<ChatMessageData>();
}

[Serializable]
public class SaveSlotInfo
{
    public string saveId;
    public string saveName;
    public string savedAt;
    public string sceneName;
}
public class SavingManager : MonoBehaviour
{
    private const string CurrentConversationFile = "current_conversation.json";

    private string SavesFolder => Path.Combine(Application.persistentDataPath, "Saves");
    private string PathFor(string saveId) => Path.Combine(SavesFolder, $"save_{saveId}.json");

    // Returns the id of the slot written, or null on failure
    public string Save(Data data, string saveId = null)
    {
        Directory.CreateDirectory(SavesFolder);

        data.saveId = string.IsNullOrEmpty(saveId) ? DateTime.Now.ToString("yyyyMMdd_HHmmss") : saveId;
        data.savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        if (string.IsNullOrWhiteSpace(data.saveName))
            data.saveName = $"Session {data.savedAt}";

        try
        {
            File.WriteAllText(PathFor(data.saveId), JsonUtility.ToJson(data, true));
            return data.saveId;
        }
        catch (Exception ex)
        {
            Debug.LogError($"Save error: {ex}");
            return null;
        }
    }

    public Data Load(string saveId)
    {
        string path = PathFor(saveId);
        if (!File.Exists(path)) return null;

        try { return JsonUtility.FromJson<Data>(File.ReadAllText(path)); }
        catch (Exception ex)
        {
            Debug.LogError($"Load error: {ex}");
            return null;
        }
    }

    public List<SaveSlotInfo> ListSaves()
    {
        var result = new List<SaveSlotInfo>();
        if (!Directory.Exists(SavesFolder)) return result;

        foreach (string file in Directory.GetFiles(SavesFolder, "save_*.json"))
        {
            try
            {
                Data d = JsonUtility.FromJson<Data>(File.ReadAllText(file));
                result.Add(new SaveSlotInfo
                {
                    saveId = d.saveId,
                    saveName = d.saveName,
                    savedAt = d.savedAt,
                    sceneName = d.sceneName
                });
            }
            catch { /* skip corrupted file */ }
        }

        result.Sort((a, b) => string.Compare(b.savedAt, a.savedAt, StringComparison.Ordinal)); // newest first
        return result;
    }

    public void Delete(string saveId)
    {
        string path = PathFor(saveId);
        if (File.Exists(path)) File.Delete(path);
    }

    // Crash-safety autosave of the live conversation (kept separate from the slots)
    public void SavePoikiConversation(List<ChatMessageData> conversation)
    {
        var wrapper = new Data { poikiConversation = conversation };
        File.WriteAllText(Path.Combine(Application.persistentDataPath, CurrentConversationFile),
                          JsonUtility.ToJson(wrapper));
    }

    public List<ChatMessageData> GetPoikiConversation()
    {
        string path = Path.Combine(Application.persistentDataPath, CurrentConversationFile);
        if (!File.Exists(path)) return new List<ChatMessageData>();

        try { return JsonUtility.FromJson<Data>(File.ReadAllText(path)).poikiConversation; }
        catch { return new List<ChatMessageData>(); }
    }
}
