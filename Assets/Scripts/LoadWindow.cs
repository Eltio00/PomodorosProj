using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class LoadWindow : MonoBehaviour
{
    [SerializeField] private SavingManager savingManager;
    [SerializeField] private MenuButtonHandler menuButtonHandler;
    [SerializeField] private GameObject slotButtonPrefab; // a Button with a TMP_Text child
    [SerializeField] private Transform listContainer;     // the Content of a ScrollView

    void OnEnable() { Refresh(); }

    private void Refresh()
    {
        foreach (Transform child in listContainer)
            Destroy(child.gameObject);

        foreach (SaveSlotInfo info in savingManager.ListSaves())
        {
            GameObject item = Instantiate(slotButtonPrefab, listContainer);
            item.GetComponentInChildren<TMP_Text>().text = $"{info.saveName}\n<size=70%>{info.savedAt}</size>";

            string id = info.saveId; // local copy, so each lambda keeps its own id
            item.GetComponent<Button>().onClick.AddListener(() =>
            {
                menuButtonHandler.LoadSession(id);
                gameObject.SetActive(false);
            });
        }
    }
}