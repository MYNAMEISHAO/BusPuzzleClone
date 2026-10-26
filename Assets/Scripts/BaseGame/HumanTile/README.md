# HumanTile: tìm script theo vai trò

```text
HumanTile/
├── Controller/            Component Human, tạo/quản lý Human và vòng đời
├── States/                Idle, Run, Jump và lớp cơ sở state
├── Simulation/            Nhịp mô phỏng, registry và cập nhật visual
├── Boarding/              Toán đường bay, thao tác collider/bóng và thông báo lên xe
├── Grid/
│   ├── HumanGridLayout.cs Bố trí Human trên map
│   ├── Navigation/       Ô đi được, traversal và dữ liệu grid
│   ├── Obstacles/        Wall, truy vấn ứng viên và kiểm tra tường
│   └── FlowField/        Xây field, cập nhật lan và chọn target
├── Movement/
│   ├── Coordination/     Kết nối Human, target, path guide và motor
│   ├── Locomotion/       Gia tốc, cua, tốc độ và áp dụng dịch chuyển
│   ├── Avoidance/        Sensor, setting ORCA và lưới hàng xóm
│   │   ├── Jobs/         Chuẩn bị dữ liệu và chạy batch ORCA
│   │   └── Solver/       Toán ORCA, constraint và chọn vận tốc
│   ├── Pathfinding/      Theo field, hướng thẳng tới xe và chọn waypoint
│   └── Congestion/       Mật độ, reservation và tìm đường vòng
├── Visual/
│   ├── Animation/        Baked animation, profile và tốc độ phát
│   └── Effects/          Nhún, idle float và bóng
└── Validation/            Bộ kiểm tra trong Unity Editor
```

## Sửa tính năng ở đâu?

`IdleState` quản lý dừng và chặn đường; `RunState` quản lý motor và yêu cầu chuyển sang nhảy.
`JumpState` kiểm tra điều kiện, tính thông số, cập nhật đường nhảy, quyết định hoàn tất/hủy và dọn dữ liệu khi thoát.
`TileHuman.BeginBoarding()` chuyển yêu cầu cho state hiện tại; chỉ `RunState` chấp nhận yêu cầu này.
Tốc độ nhảy được chụp trước `RunState.Exit()`. Mỗi Human tái sử dụng các instance state của riêng mình.

| Muốn sửa | File/nhóm chính |
|---|---|
| Tốc độ, gia tốc, giảm tốc trước xe | `Movement/Locomotion/HumanSpeedPolicy.cs` |
| Setting motor, random tốc độ theo kích thước | `Movement/Locomotion/HumanMovementMotor.cs` |
| Đổi hướng và giới hạn cua | `Movement/Locomotion/HumanMovementMotor.Steering.cs` |
| Khoảng né, time horizon, lực tách chồng lấn | `Movement/Avoidance/HumanSteeringSolver.cs` |
| Tìm hàng xóm | `Movement/Avoidance/HumanNeighbourGrid.cs`, `Avoidance/Jobs/` |
| Công thức né và đẩy | `Movement/Avoidance/Solver/` |
| Đánh giá tắc, giữ đường vòng, chọn hướng | `Movement/Pathfinding/HumanPathGuide.*.cs` |
| Tìm đường vòng theo mật độ | `Movement/Congestion/` |
| Xây/cập nhật flow field | `Grid/FlowField/` |
| Thời gian bay và quỹ đạo | `Boarding/HumanBoardingMotion.cs` |
| Điều kiện được lên xe, dừng/nhún và bắt đầu boarding | `Boarding/TileHuman.Boarding.cs` |
| Setting boarding trong Inspector | `Controller/TileHuman.cs` |
| Animation và bóng | `Visual/Animation/`, `Visual/Effects/` |
| Thứ tự chạy các hệ thống | `Simulation/HumanSimulation.cs` |

## Quy ước

- Giữ file `.meta` khi di chuyển script để không mất GUID của prefab/scene.
- File `TênClass.VaiTrò.cs` là một phần của `partial class`, không phải component mới để gắn lên GameObject.
- `HumanSteeringSolver` hiện là component chứa setting ORCA; toán giải thật nằm ở `Avoidance/Solver`.
- Validation vẫn cùng assembly runtime, được bao bởi `UNITY_EDITOR`. Không chuyển riêng các phần partial vào thư mục đặc biệt `Editor`.
- Các thư mục trên chỉ tổ chức mã nguồn; không đổi namespace, lịch cập nhật, cache hay thuật toán.
- Chạy bộ kiểm tra bằng menu **Tools → Bus Puzzle → Validate Crowd Pipeline** ngoài Play Mode.
