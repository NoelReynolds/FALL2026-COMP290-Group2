using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// Attach once to each of the seven slot rows, as before.
[DisallowMultipleComponent]
public class CampaignSaveSlotUI : MonoBehaviour
{
    [SerializeField, Range(1, 7)] private int slotNumber = 1;
    [SerializeField] private TMP_Text slotText;
    [SerializeField] private Button loadButton;
    [SerializeField] private TMP_Text loadButtonText;
    [SerializeField] private Button saveButton;
    [SerializeField] private TMP_Text saveButtonText;
    [SerializeField] private TMP_Text statusText;

    [Header("Slot assignment")]
    [Tooltip("If seven slot rows share a parent, assign slots 1-7 in hierarchy order.")]
    [SerializeField] private bool autoAssignFromHierarchy = true;
    [Tooltip("Optional: set the SAME root on all seven rows if nested in separate containers.")]
    [SerializeField] private Transform slotGroupRoot;

    [Header("Optional delete button")]
    [SerializeField] private Button deleteButton;
    [SerializeField] private TMP_Text deleteButtonText;

    private int effectiveSlot;
    private bool confirmOverwrite;
    private bool confirmDelete;
    private float confirmUntil;
    private bool loadWired, saveWired, deleteWired;
    private string setupError;

    private List<CampaignSaveSlotUI> GetRows()
    {
        var rows = new List<CampaignSaveSlotUI>();
        if (slotGroupRoot != null)
        {
            // GetComponentsInChildren includes inactive rows in hierarchy order.
            rows.AddRange(slotGroupRoot.GetComponentsInChildren<CampaignSaveSlotUI>(true));
        }
        else if (transform.parent != null)
        {
            foreach (Transform child in transform.parent)
            {
                var row = child.GetComponent<CampaignSaveSlotUI>();
                if (row != null) rows.Add(row);
            }
        }
        else
        {
            rows.Add(this);
        }
        return rows;
    }

    private bool ResolveSlot()
    {
        effectiveSlot = 0;
        setupError = null;
        List<CampaignSaveSlotUI> rows = GetRows();

        int rowIndex = rows.IndexOf(this);
        if (rowIndex < 0)
        {
            setupError = "This row is outside its assigned Slot Group Root.";
            return false;
        }

        bool automatic = rows.Count == CampaignSaveSlots.SlotCount;
        foreach (CampaignSaveSlotUI row in rows)
        {
            // All rows must agree on the numbering mode and group root.
            if (!row.autoAssignFromHierarchy || row.slotGroupRoot != slotGroupRoot)
                automatic = false;
        }

        if (automatic)
        {
            effectiveSlot = rowIndex + 1;
        }
        else
        {
            effectiveSlot = slotNumber;
            foreach (CampaignSaveSlotUI row in rows)
            {
                if (row != this && row.slotNumber == slotNumber)
                {
                    setupError = $"Duplicate slot {slotNumber}. Set unique Slot Numbers 1-7 " +
                        "or group seven rows under the same parent.";
                    effectiveSlot = 0;
                    return false;
                }
            }

            if (effectiveSlot < 1 || effectiveSlot > CampaignSaveSlots.SlotCount)
            {
                setupError = "Slot Number must be 1-7.";
                effectiveSlot = 0;
                return false;
            }
        }

        Debug.Log($"[CampaignSave UI] {name} -> slot {effectiveSlot:00}: " +
                  CampaignSaveSlots.GetSlotFilePath(effectiveSlot), this);
        return true;
    }

    private bool OwnsButton(Button button)
    {
        return button != null &&
               (button.transform == transform || button.transform.IsChildOf(transform));
    }

    private bool Wire(Button button, UnityAction action)
    {
        if (button == null) return false;
        if (!OwnsButton(button))
        {
            Debug.LogError($"[CampaignSave UI] {name} has a button reference outside this row. " +
                           "Assign its own button in the Inspector.", this);
            return false;
        }

        // Duplicate rows sometimes retain old Inspector OnClick bindings.
        // Disable only callbacks into the old slot-row Save/Load/Delete methods,
        // preserving any unrelated persistent events on the button.
        for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
        {
            string method = button.onClick.GetPersistentMethodName(i);
            if (button.onClick.GetPersistentTarget(i) is CampaignSaveSlotUI &&
                (method == nameof(SaveSlot) || method == nameof(LoadSlot) || method == nameof(DeleteSlot)))
            {
                button.onClick.SetPersistentListenerState(i, UnityEventCallState.Off);
            }
        }

        button.onClick.RemoveListener(action);
        button.onClick.AddListener(action);
        return true;
    }

    private void OnEnable()
    {
        ResetConfirmation();
        loadWired = saveWired = deleteWired = false;
        ResolveSlot();

        // Never wire one physical button to multiple operations.
        bool sharedButton = (loadButton != null && loadButton == saveButton) ||
                            (deleteButton != null &&
                             (deleteButton == loadButton || deleteButton == saveButton));
        if (sharedButton)
        {
            setupError = "Load, Save and Delete must use different buttons.";
            effectiveSlot = 0;
        }

        if (effectiveSlot != 0)
        {
            loadWired = Wire(loadButton, LoadSlot);
            saveWired = Wire(saveButton, SaveSlot);
            deleteWired = Wire(deleteButton, DeleteSlot);
        }
        else
        {
            Debug.LogError("[CampaignSave UI] " + name + ": " + setupError, this);
        }

        CampaignSaveSlots.Changed -= Refresh;
        CampaignSaveSlots.Changed += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        if (loadWired && loadButton != null) loadButton.onClick.RemoveListener(LoadSlot);
        if (saveWired && saveButton != null) saveButton.onClick.RemoveListener(SaveSlot);
        if (deleteWired && deleteButton != null) deleteButton.onClick.RemoveListener(DeleteSlot);
        loadWired = saveWired = deleteWired = false;
        CampaignSaveSlots.Changed -= Refresh;
        ResetConfirmation();
    }

    private void ResetConfirmation()
    {
        confirmOverwrite = false;
        confirmDelete = false;
        confirmUntil = 0f;
    }

    private void Update()
    {
        if ((confirmOverwrite || confirmDelete) && Time.unscaledTime > confirmUntil)
        {
            ResetConfirmation();
            Refresh();
            Status("");
        }
    }

    public void Refresh()
    {
        if (effectiveSlot == 0)
        {
            if (slotText != null) slotText.text = "INVALID SLOT SETUP";
            if (OwnsButton(loadButton)) loadButton.interactable = false;
            if (OwnsButton(saveButton)) saveButton.interactable = false;
            if (OwnsButton(deleteButton)) deleteButton.interactable = false;
            if (statusText != null) statusText.text = setupError;
            return;
        }

        bool exists = CampaignSaveSlots.Exists(effectiveSlot);
        bool valid = CampaignSaveSlots.TryRead(effectiveSlot, out CampaignSaveSlots.SaveData data, out _);
        string active = CampaignSaveSlots.ActiveSlot == effectiveSlot ? " [ACTIVE]" : "";

        if (slotText != null)
        {
            slotText.text = valid
                ? $"FILE {effectiveSlot}{active}\nStage {data.resumeLevel}  |  Keys " +
                  $"{CampaignSaveSlots.CountKeys(data.keyMask)}/{BossKeyProgress.KeyCount}" +
                  (data.campaignCompleted ? "  |  COMPLETE" : "")
                : $"FILE {effectiveSlot}{active}\n" +
                  (exists ? "SAVE UNREADABLE" : "EMPTY");
        }

        if (loadWired) loadButton.interactable = valid || !exists;
        if (saveWired) saveButton.interactable = true;
        if (deleteWired) deleteButton.interactable = exists;
        if (loadButtonText != null) loadButtonText.text = exists ? "LOAD" : "NEW GAME";
        if (saveButtonText != null) saveButtonText.text = confirmOverwrite ? "CONFIRM SAVE" : "SAVE";
        if (deleteButtonText != null) deleteButtonText.text = confirmDelete ? "CONFIRM DELETE" : "DELETE";
    }

    public void SaveSlot()
    {
        if (effectiveSlot == 0) return;

        if (CampaignSaveSlots.Exists(effectiveSlot) &&
            (!confirmOverwrite || Time.unscaledTime > confirmUntil))
        {
            ResetConfirmation();
            confirmOverwrite = true;
            confirmUntil = Time.unscaledTime + 8f;
            Refresh();
            Status("Press Save again to overwrite file " + effectiveSlot + ".");
            return;
        }

        ResetConfirmation();
        if (CampaignSaveSlots.SaveCurrentToSlot(effectiveSlot, out string error))
            Status("Saved file " + effectiveSlot + ".");
        else
            Status("Save failed: " + error);
        Refresh();
    }

    public void LoadSlot()
    {
        if (effectiveSlot == 0) return;
        ResetConfirmation();

        if (!CampaignSaveSlots.LoadOrCreate(effectiveSlot, out string error))
        {
            Status("Load failed: " + error);
            Refresh();
        }
    }

    public void DeleteSlot()
    {
        if (effectiveSlot == 0 || !CampaignSaveSlots.Exists(effectiveSlot)) return;

        if (!confirmDelete || Time.unscaledTime > confirmUntil)
        {
            ResetConfirmation();
            confirmDelete = true;
            confirmUntil = Time.unscaledTime + 8f;
            Refresh();
            Status("Press Delete again to delete file " + effectiveSlot + ".");
            return;
        }

        ResetConfirmation();
        if (CampaignSaveSlots.DeleteSlot(effectiveSlot, out string error))
            Status("Deleted file " + effectiveSlot + ".");
        else
            Status("Delete failed: " + error);

        Refresh();
    }

    private void Status(string message)
    {
        if (statusText != null) statusText.text = message;
        if (!string.IsNullOrEmpty(message))
            Debug.Log("[CampaignSave UI] " + message, this);
    }
}
