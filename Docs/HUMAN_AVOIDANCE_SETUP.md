# Thiết lập HumanTile né nhau

Đã tích hợp vào `HumanLocalMovement`. Không cần thêm component điều phối vào scene, không cần NavMesh hay package bên ngoài.

## Cách hoạt động

1. **Waypoint:** giữ `GridExitPath` và `HumanPathPlanner`. Kiểm tra cả hành trình bằng capsule trước khi đi. Chỉ bỏ qua waypoint gần khi đoạn nối tới waypoint tiếp theo cũng thông thoáng.
2. **Điều phối trước xuất phát:** `HumanTraffic` so sánh chuyển động dự kiến qua từng đoạn waypoint trong `Departure Horizon`. Nếu khoảng cách dự kiến không đủ, `BeginRun` trả về false trước khi giữ ghế hoặc đánh dấu ô trống. `Level.LateUpdate` tự thử lại ở frame sau. Các lượt xuất phát cùng frame cũng được kiểm tra với nhau.
3. **ORCA đơn giản trên XZ:** mỗi cặp nhân vật đang chạy chia đôi phần điều chỉnh vận tốc. Bộ giải tìm vận tốc gần hướng waypoint trong các nửa mặt phẳng an toàn và giới hạn tốc độ. Các nhân vật đọc vị trí/vận tốc từ cùng một snapshot đầu bước vật lý. Vật cản đứng yên được xử lý bằng capsule, không phải ORCA polygon.
4. **Khóa phía né:** ưu tiên bên phải theo hướng đi; nếu đã lệch rõ sang một bên thì giữ bên đó. Hướng tham chiếu được giữ trong lần né, không quay theo waypoint mỗi frame. Chỉ nhả khóa sau khi nguy cơ đã hết đủ `Side Release Delay`. Khi phía đã khóa bị chặn thì chờ, không đảo bên liên tục.
5. **Chốt vật lý:** capsule/ray kiểm tra cả người đứng và chạy trước khi dịch chuyển. Vận tốc thực sau khi bị chặn được dùng cho bước tiếp theo. Không có vùng miễn va chạm ở cửa xe.

## Setup trong Unity

1. Để Unity import/compile các script, rồi mở prefab `Assets/Resources/Prefabs/Generated/Human.prefab`.
2. Trên **Human Local Movement**, giữ **Body** trỏ tới CapsuleCollider hiện có. Collider phải bao trọn thân người và dựng theo trục Y. Không để Rigidbody động hoặc script khác cùng điều khiển vị trí. Script tự bật trigger để di chuyển bằng transform và chủ động truy vấn va chạm.
3. **Obstacle Mask** hiện lưu giá trị 64 (layer 6). Phải bao gồm layer của tất cả human và vật cản muốn chặn. Nếu tường/xe nằm layer khác, thêm các layer đó; loại layer nền và trigger trang trí. Xe đích được tự bỏ qua để nhân vật có thể tới điểm lên xe.
4. **Obstacle Check Radius = 0** lấy bán kính từ bounds collider trong world space. Chỉ nhập số dương nếu muốn tự đặt bán kính theo world units. Không đặt nhỏ hơn phần thân cần bảo vệ. **Obstacle Check Distance = 0** dùng độ dài bước cần kiểm tra; thường để 0.
5. Các field mới có mặc định trong script; prefab hiện có tự dùng chúng khi Unity deserialize. Kiểm tra Inspector và Apply nếu thay thông số. Giữ **Speed = 3**, **Turn Speed = 12** của prefab hiện tại.

| Thông số | Mặc định | Ý nghĩa |
|---|---:|---|
| Time Horizon | 0.65 s | Khoảng nhìn trước khi né người đang chạy |
| Neighbor Distance | 3 | Khoảng tìm người theo số ô; tự mở rộng theo tốc độ và horizon |
| Separation | 0.03 | Khoảng đệm giữa hai người, nhân với khoảng cách ô |
| Side Bias | 0.2 | Độ thiên vận tốc sang phía đã khóa |
| Side Release Delay | 0.35 s | Thời gian hết nguy cơ trước khi nhả khóa |
| Waypoint Tolerance | 0.04 | Dung sai waypoint trung gian, theo khoảng cách ô |
| Departure Horizon | 1.25 s | Khoảng thời gian kiểm tra xung đột trước xuất phát |
| Departure Gap | 0.08 | Khoảng đệm điều phối, theo khoảng cách ô |

Không cần chỉnh `TileHuman`, `Level`, scene hoặc hệ thống giữ ghế. Nhân vật bị trì hoãn vẫn ở Idle và ô vẫn bị chiếm. Điều phối chỉ trì hoãn vì nhân vật đang chạy nên không tạo bộ đếm chờ độc lập gây báo thua giả khi không có ai chạy.

## Tinh chỉnh và kiểm tra Play Mode

- Bật **Draw Debug Rays**: vàng tới waypoint, xanh lá vận tốc thực, cyan phía đang khóa. Bật Gizmos khi quan sát.
- Chọn nhiều xe khác màu, tạo dòng giao cắt và người cùng tới một xe. Quan sát nhân vật chờ xuất phát, không giật đổi bên, không lên xe từ xa, và bộ đếm người/ghế về đúng.
- Tăng `Departure Horizon` hoặc `Departure Gap` nếu khu vực xuất phát đông. Đổi lại, lưu lượng sẽ giảm. Giảm dần nếu nhân vật chờ quá nhiều.
- Tăng `Time Horizon` vừa phải nếu né quá muộn; horizon lớn có thể khiến nhân vật chậm từ xa. Giảm `Side Bias` nếu né ngang quá mạnh.
- Thử lại màn khi đang có người chạy để kiểm tra danh sách điều phối được dọn.
- Đảm bảo đường hẹp rộng hơn đường kính collider cộng khoảng đệm. Nếu prefab sinh ra đã chồng collider, sửa bán kính/khoảng cách spawn; hệ thống không đẩy cưỡng bức người ra khỏi nhau.

## Giới hạn và xác minh

Đây là ORCA đơn giản với bảo vệ capsule, không phải mô phỏng đám đông có bảo đảm thoát mọi nút thắt. Khi các ràng buộc không khả thi, nhân vật dừng. Chưa có cơ chế tự tìm lại đường khi vật cản động làm tắc lâu, ưu tiên công bằng theo thời gian chờ, hay đặt chỗ toàn hành trình. Điều phối giả định tốc độ danh định trong khoảng nhìn trước; ORCA và capsule xử lý sai lệch khi chạy thực tế. Bộ kiểm tra vật lý cuối mỗi bước là tuần tự theo Unity nên kết quả không hoàn toàn độc lập thứ tự tick.

Đã biên dịch mã runtime cùng các dependency có trong project và chạy kiểm tra toán học: giới hạn tốc độ, giao các ràng buộc, tập bất khả thi, giao cắt giữa hai thời điểm, hai dòng song song, vị trí trùng, mô phỏng đối đầu và 1.000 bộ ràng buộc ngẫu nhiên. Các kiểm tra này không thay thế Play Mode với map/prefab thực; chưa xác minh hình ảnh gameplay trong Unity.

Mã kiểm tra tái chạy nằm ở `Tests/HumanAvoidanceChecks.cs` ngoài Assets để không vào build game. Biên dịch cùng `HumanAvoidance.cs`, tham chiếu UnityEngine.CoreModule và netstandard rồi chạy bằng Mono đi kèm Unity.

Tham khảo thuật toán: [RVO2 / ORCA](https://gamma.cs.unc.edu/RVO2/). Bộ giải trong project là bản nhỏ chuyên cho vận tốc 2D; không thêm thư viện RVO2.
