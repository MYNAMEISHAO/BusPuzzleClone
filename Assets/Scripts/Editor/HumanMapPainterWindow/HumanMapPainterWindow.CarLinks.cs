using UnityEditor;
using UnityEngine;

namespace BusPuzzle3D.Editor
{
    public partial class HumanMapPainterWindow
    {
        private CarData pendingLinkCar;

        private void DrawCarLinkControls(CarData car)
        {
            if (pendingLinkCar != null && FindCarColumn(pendingLinkCar) < 0) pendingLinkCar = null;
            if (car.linkId > 0)
            {
                if (DrawCarStateButton("✓ Đang nối — Bỏ nối", true))
                {
                    UnlinkCar(car);
                    Repaint();
                }
                return;
            }
            string label = pendingLinkCar == car ? "Hủy chọn nối" : pendingLinkCar == null ? "Nối xe…" : "Nối với xe đã chọn";
            if (!DrawCarStateButton(label, pendingLinkCar == car)) return;
            pendingSwapCar = null;
            if (pendingLinkCar == car) { pendingLinkCar = null; return; }
            if (pendingLinkCar == null) { pendingLinkCar = car; return; }
            if (FindCarColumn(pendingLinkCar) == FindCarColumn(car))
            {
                ShowNotification(new GUIContent("Chọn xe ở cột khác để cả hai có thể cùng lên đầu hàng."));
                return;
            }
            int id = 1;
            foreach (var column in carColumns)
            foreach (var candidate in column.cars) id = Mathf.Max(id, candidate.linkId + 1);
            RecordToolUndo("Link cars");
            pendingLinkCar.linkId = car.linkId = id;
            pendingLinkCar = null;
            Repaint();
        }

        private int FindCarColumn(CarData car)
        {
            for (int i = 0; i < carColumns.Count; i++)
                if (carColumns[i].cars.Contains(car)) return i;
            return -1;
        }

        private void UnlinkCar(CarData car, bool recordUndo = true)
        {
            int id = car.linkId;
            if (id <= 0) return;
            if (recordUndo) RecordToolUndo("Unlink cars");
            foreach (var column in carColumns)
            foreach (var candidate in column.cars)
                if (candidate.linkId == id) candidate.linkId = 0;
            if (pendingLinkCar == car) pendingLinkCar = null;
        }

        private void DeleteLinkedCar(CarColumnDraft column, CarData car)
        {
            UnlinkCar(car, false);
            if (pendingLinkCar == car) pendingLinkCar = null;
            column.cars.Remove(car);
        }
    }
}
