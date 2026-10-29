# Các lớp dữ liệu và thực thể

- `CarData`: cấu hình một xe trong level (màu, số ghế, giấu màu, mã cặp nối).
- `CarLineData`: danh sách cấu hình xe trong một cột.
- `LevelData`: asset cấu hình level; giữ nguyên các field và GUID khi chuyển thư mục.
- `LinkedCar`: thực thể runtime của một cặp, giữ `FirstCar`, `SecondCar`, `Id` và trạng thái liên kết.

Luồng tải level:
1. `Level` gọi `CarContainer.OnInit`: spawn toàn bộ xe, tạo ID theo thứ tự cột/hàng và bảng tra ID → Car.
2. `Level` gọi `LinkedCarContainer.OnInit`: đọc `linkId` từ dữ liệu cũ thành danh sách `LinkedCarData` chứa ID hai xe, tra hai xe đã spawn rồi tạo `LinkedCar` và dây.
3. `CarLine` chỉ giữ hàng và sắp vị trí; không tự spawn xe.

`LinkedCarData` là bản ghi dùng lúc tải. ID xe chỉ có giá trị trong lần tải hiện tại, không phải ID lưu save game.
Asset và Editor vẫn dùng `linkId` hiện có; không cần chuyển đổi lại các level đã thiết kế.
Hai xe cùng tham chiếu thực thể này qua `Car.Connection`.
`Level` kiểm tra nhóm xe và cấp đủ slot trước khi phá liên kết và cho xe di chuyển.
`CarLink` nghe sự kiện của `LinkedCar` để vẽ dây và chạy hiệu ứng; xóa riêng phần hiển thị không mở khóa cặp xe.
Khi trả xe về pool, `Release()` gỡ tham chiếu ở cả hai đầu và dọn hiệu ứng còn lại.
Khi tải lại level, `LinkedCarContainer.Clear()` giải phóng các cặp trước khi `CarContainer` trả xe về pool và xóa bảng ID.

Các MonoBehaviour điều khiển gameplay vẫn nằm trong thư mục chức năng tương ứng.

## Key và Lock

- `CarData.SpecialType` trả về một loại duy nhất: Normal, Hidden hoặc Locked. Dùng `SetSpecialType()` để đổi loại; `hiddenColor` chỉ được giữ để đọc level cũ. `linkId` độc lập với loại xe.
- `MapKeyData` lưu góc dưới-trái và kích thước vùng trống. Trong tool, người thiết kế bấm góc trên-trái; tool chuyển sang tọa độ dữ liệu và xóa Human trong toàn vùng.
- `LevelData.keys` lưu danh sách Key; `LevelKeyRules` yêu cầu đủ một Lock cho mỗi Key và không cho vùng Key chồng nhau, vượt biên hoặc chứa Human.
- `KeyContainer` (MonoBehaviour) giữ hàng đợi xe Lock theo thứ tự đỗ. Một ô kề cạnh vùng Key đi được trên navigation grid là đủ để nhặt; không tính ô chéo, ô thuộc chính vùng Key hoặc ngoài map.
- Key chỉ bắt đầu bay khi có xe Lock đỗ chờ. Xe chỉ nhận Human sau khi bay và mở khóa xong. Nếu xe biến mất giữa chừng, Key được trả lại.
- `Lock` là MonoBehaviour trên prefab Lock, chứa Padlock/Shackle và Chain thẳng 4 mắt xích (mesh lưu sẵn). Car spawn qua SimplePool khi Locked và trả về pool khi mở khóa/thu hồi xe. GlobalPrefabConfig giữ LockPrefab; không dựng mesh lúc chơi.
- `Level → KeyContainer → Key`: container quản lý danh sách, hàng đợi và tick; mỗi Key có Idle/Fly/Unlock riêng. `Key` spawn `GlobalPrefabConfig.KeyPrefab` bằng SimplePool khi chơi, instantiate khi preview. Prefab cần component `Key`; Spawn Height chỉnh độ cao, Float Height/Period chỉnh floating. `Resources/Prefabs/Generated/Key.prefab` dùng mesh/material lưu sẵn; khi dọn trả về pool hoặc hủy preview, không hủy asset dùng chung. Có thể thay prefab qua config; giữ trục dài theo X và mặt chìa trên mặt phẳng XZ.

Thử trong Human Map Painter: chọn Đặt KEY, chọn 5×4 hoặc 4×3, bấm vùng map; sang Xếp xe, bật Lock cho đúng số xe và cân lại số ghế theo bảng màu cố định dưới cửa sổ. Dùng Tẩy để xóa một Key. Các setting thời gian nằm trên component Key trong Key.prefab (Rise/Spin/Aim/Insert/Wait Before Turn/Turn); Flight Acceleration chỉnh gia tốc bay.

Human Idle/Run/Jump chọn và tick animation qua IHumanState; HumanVisual chỉ thực thi hiển thị/baked animation. AnimationManager dùng chung phép tính floating cho Idle Human/Key và fly cho Key. KeyFlyState nâng thẳng đứng, quay quanh world Y, hướng đầu chìa và bay tăng tốc. KeyUnlockState căn KeyTip vào KeyHole, cắm/chờ/vặn rồi spawn LockSmokeBurst và LockChainBurst qua SimplePool. Chỉ hoàn tất mở khóa sau khi Smoke tan hết; mắt xích sống lâu hơn và EffectManager tự thu hồi khi hết hạt. Hai prefab dùng ParticleSystem thuần, chỉnh toàn bộ chuyển động và tuổi thọ trong Inspector, không dùng PooledLockEffect. CarLockReaction.controller/LockReaction.anim điều khiển nhún xe ở hai nhịp cắm và nổ; Lock gắn vào mesh thân xe đang animate để đi theo độ nghiêng.
