# Hút human vào xe

Đã tích hợp vào Car, CarMagnet, TileHuman và luồng đếm người/ghế hiện có. Dùng `TW.Utility.DesignPattern.SimplePool` đang có trong project.

## Luồng hoạt động

1. Human giữ ghế trước khi chạy. Đích tiếp cận là vị trí object CarMagnet.
2. Khi human vào trigger hoặc tới gần CarMagnet, chỉ xe đích đang đỗ và có reservation của human mới được hút.
3. Human chuyển sang `IsBoarding`: dừng chạy, chuyển animation sang Idle qua state hiện có, ẩn nhãn YOU và tắt các collider trong thời gian bay.
4. Human bay theo đường cong và thu nhỏ về Suck Point. Điểm đích được đọc mỗi bước, không chụp cố định từ lúc bắt đầu.
5. Khi hiệu ứng hoàn tất mới tiêu thụ reservation, cộng Boarded, giảm Remaining/RunningCount và bỏ tham chiếu human khỏi grid. Human được trả về pool; không Destroy.
6. Xe chỉ rời ô đỗ/trả về pool khi ghế cuối cùng hoàn tất. Dispatch/win check chạy sau khi cả bộ đếm human và ghế đã cập nhật.

## Setup

Prefab `Assets/Resources/Prefabs/Generated/Car.prefab` đã có object CarMagnet, trigger và Suck Point; đã sửa liên kết class cho khớp tên file `CarMagnet.cs`. Không cần thêm component thứ hai.

Chọn object con **CarMagnet** trong prefab xe:

| Field | Mặc định | Công dụng |
|---|---:|---|
| Suck Point | Giữ điểm đã gán | Điểm kết thúc hiệu ứng. Đặt trong thân xe; nên là con của xe. |
| Suck Duration | 0.35 giây | Thời gian hút. Tăng lên 0.5–0.6 nếu muốn nhìn rõ hơn. |
| Capture Radius | 0.65 world units | Khoảng cách ngang để tự bắt đầu hút nếu không nhận trigger. |
| Arc Height | 0.4 world units | Độ nhô của đường bay. Đặt 0 để hút thẳng. |

Đặt CarMagnet ở cửa/điểm tiếp cận xe, Suck Point ở bên trong xe. Trigger đang có cũng có thể bắt đầu hiệu ứng khi human chạm vào. Nếu muốn chỉ hút khi rất gần, thu nhỏ cả trigger lẫn Capture Radius. Bán kính dự phòng đo trên mặt phẳng XZ, phù hợp gameplay cùng mặt đất của project.

Giữ Rigidbody kinematic trên human và trigger Is Trigger trên vùng hút nếu dùng callback vật lý. Kiểm tra layer collision matrix nếu callback không đến; cơ chế khoảng cách vẫn hoạt động với human ở layer Ignore Raycast.

Nếu một prefab xe khác không có CarMagnet, Car.OnInit sẽ thêm component tại gốc xe và dùng Car Point làm Suck Point. Nên tự bố trí CarMagnet trong prefab để kiểm soát vị trí cửa xe.

## Restart và pool

- Khi dừng gameplay hoặc tắt human đang bị hút, hiệu ứng bị hủy; scale, vị trí bắt đầu và trạng thái enabled của từng collider được khôi phục. Không cộng ghế cho hiệu ứng chưa hoàn tất.
- Khi trả human về pool, dừng movement và bỏ reservation còn lại. OnInit bật lại movement và reset state khi spawn lại.
- Khi tải màn mới, dọn human trước xe để không giữ tham chiếu xe đã được tái sử dụng; coroutine dispatch cũ cũng được dừng.
- Trong gameplay thông thường, không tự tắt/despawn xe còn human đang giữ ghế. Việc tắt vùng hút riêng lẻ sẽ hủy hiệu ứng hiện tại; chưa có cơ chế chuyển reservation sang xe khác.

## Đã kiểm tra

Biên dịch các script runtime với dependency hiện có và cấu hình Editor/Input System: thành công.

13 kiểm tra trong Play Mode của project Unity tạm: không có reservation, đúng xe, sai xe, khóa trạng thái/collider, trigger lặp, nội suy/thu nhỏ trước khi cộng ghế, hủy và khôi phục, hút lại, bộ đếm/grid, hoàn tất một lần, trả/reuse pool, reservation trên human reuse và ghế cuối cùng giải phóng slot/xe.

Chưa quan sát hình ảnh hiệu ứng trên scene chính của bạn. Chạy thử một xe, nhiều human cùng xe và Restart giữa lúc hút để tinh chỉnh vị trí Suck Point/độ cao đường bay.

`Tests/BoardingVerification.cs` là runner cho project kiểm thử Unity riêng ở batch mode, có lệnh thoát Unity sau khi chạy. Không gọi runner này trong phiên Editor đang làm việc.
