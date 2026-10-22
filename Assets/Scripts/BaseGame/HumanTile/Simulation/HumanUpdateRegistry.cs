using System.Collections.Generic;
using UnityEngine;

namespace BusPuzzle3D
{
    // Snapshot có generation để bỏ qua đối tượng đã despawn hoặc đăng ký lại giữa tick.
    // Một registry chỉ có một người đọc snapshot tại một thời điểm.
    internal sealed class HumanUpdateRegistry<T> where T : Object
    {
        private readonly Dictionary<T, int> members = new Dictionary<T, int>();
        private readonly List<KeyValuePair<T, int>> snapshot = new List<KeyValuePair<T, int>>();
        private int generation;

        public void Add(T item)
        {
            if (!members.ContainsKey(item))
            {
                members.Add(item, ++generation);
            }
        }

        public void Remove(T item)
        {
            members.Remove(item);
        }

        // Tái sử dụng bộ nhớ; Add/Remove không sửa snapshot đang được duyệt.
        // Không gọi Capture lồng nhau: lần gọi sau sẽ thay nội dung list trả về.
        // Người đọc luôn gọi Valid trước khi truy cập một entry trong snapshot.
        public List<KeyValuePair<T, int>> Capture()
        {
            snapshot.Clear();
            foreach (var pair in members)
            {
                snapshot.Add(pair);
            }
            return snapshot;
        }

        // Unity-null và generation đều cần thiết khi đối tượng được lấy lại từ pool.
        public bool Valid(KeyValuePair<T, int> item)
        {
            if (item.Key == null)
            {
                return false;
            }

            return members.TryGetValue(item.Key, out int version)
                && version == item.Value;
        }
    }
}
