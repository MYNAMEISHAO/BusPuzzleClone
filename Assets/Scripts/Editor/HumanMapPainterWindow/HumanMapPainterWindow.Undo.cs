using UnityEditor;
using UnityEngine;

namespace BusPuzzle3D.Editor
{
    public partial class HumanMapPainterWindow
    {
        private bool strokeUndoRecorded;
        private GameObject liveLevelPreview;

        private void RecordToolUndo(string label)
        {
            // A drag stroke can change hundreds of cells across several GUI events.
            // Capture its starting state once so one Undo restores the whole stroke.
            if (dragging && strokeUndoRecorded) return;
            Undo.RegisterCompleteObjectUndo(this, label);
            if (dragging) strokeUndoRecorded = true;
        }

        private bool HandleUndoShortcut()
        {
            Event e = Event.current;
            if (e.type != EventType.KeyDown || (!e.control && !e.command) || e.alt) return false;
            bool redo = e.keyCode == KeyCode.Y || (e.keyCode == KeyCode.Z && e.shift);
            if (!redo && e.keyCode != KeyCode.Z) return false;
            dragging = hasLastCell = strokeUndoRecorded = false;
            GUI.FocusControl(null);
            Undo.FlushUndoRecordObjects();
            if (redo) Undo.PerformRedo(); else Undo.PerformUndo();
            e.Use();
            return true;
        }

        private void OnToolUndoRedo()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            dragging = hasLastCell = strokeUndoRecorded = false;
            CancelCarDrag();
            pendingLinkCar = null;
            pendingSwapCar = null;
            selectedGlassIndex = -1;
            ClearImportPreview();
            requestedSize = size;
            // Preview objects are disposable; restore the design, then recreate visuals.
            if (liveLevelPreview != null && liveLevelPreview != ownedLevelPreview)
                DestroyImmediate(liveLevelPreview);
            DestroyLevelPreview();
            DetectBaseMap();
            RebuildPreview();
            Repaint();
            SceneView.RepaintAll();
        }
    }
}
