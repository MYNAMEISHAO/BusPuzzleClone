# Kiến trúc mô phỏng Human

## Ranh giới trách nhiệm

| Module | Vai trò | Dòng |
|---|---|---:|
| [HumanUpdateManager](BaseGame/HumanTile/Simulation/HumanUpdateManager.cs) | Điểm vào Unity, đăng ký và chuyển tiếp API. | 66 |
| [HumanUpdateRegistry](BaseGame/HumanTile/Simulation/HumanUpdateRegistry.cs) | Snapshot/generation bảo vệ khi despawn và đăng ký lại. | 52 |
| [HumanSimulation](BaseGame/HumanTile/Simulation/HumanSimulation.cs) | Chuẩn bị grid, tick Human, ORCA và áp dụng motion theo đúng thứ tự. | 70 |
| [HumanVisualScheduler](BaseGame/HumanTile/Simulation/HumanVisualScheduler.cs) | Quản lý wake/sleep và cập nhật visual theo frame. | 52 |
| [HumanBoardingMotion](BaseGame/HumanTile/Boarding/HumanBoardingMotion.cs) | Struct sở hữu đồng hồ nhún/bay và tính vị trí, scale. | 64 |
| [HumanSpeedPolicy](BaseGame/HumanTile/Movement/Locomotion/HumanSpeedPolicy.cs) | Hàm thuần tính tốc độ theo size, góc cua và vùng tiếp cận. | 51 |
| [HumanCrowdValidation.SimulationModules](BaseGame/HumanTile/Validation/HumanCrowdValidation.SimulationModules.cs) | Kiểm tra registry, boarding và speed trong Unity Editor. | 74 |

## Luồng cập nhật

FixedUpdate → HumanSimulation → chuẩn bị grid chung → TileHuman/Movement tạo yêu cầu → HumanAvoidanceJobs giải ORCA → HumanMotionJobs áp dụng chuyển động.

Update → HumanVisualScheduler → HumanVisual. Animation và shadow đọc tiến trình của TileHuman; không quyết định thời gian bay.

## Boarding

- TileHuman giữ quyền quyết định có thể boarding, reservation, state, collider, xác nhận lên xe và trả pool.
- HumanBoardingMotion chỉ nhận số liệu và Vector3. Không giữ Car, Transform, GameObject hoặc tham chiếu đến pool.
- HumanVisual tiếp tục cung cấp setting nhún hiện có. TileHuman đọc setting đó một lần để khởi tạo motion.
- Tốc độ đầu vào được chụp trước movement.Stop; Human cuối vẫn nhún đứng yên và có slope đầu bằng 0.
- Motion được lưu bằng struct trong TileHuman, không tạo đối tượng heap mới cho từng lần boarding.
- Các setting Inspector vẫn nằm ở component cũ; không cần gắn component mới hoặc sửa prefab.

## Tốc độ và né nhau

- Motor thu thập trạng thái và gọi HumanSpeedPolicy để tính tốc độ mong muốn.
- ORCA vẫn là nơi chọn vận tốc tránh va chạm; không ép minSpeed lên kết quả solver.
- Công thức gia tốc, đường bay, nhịp FixedUpdate, ngân sách route và cache được giữ nguyên.

## Cách mở rộng

- Chỉnh hình dạng/đồng hồ bay: HumanBoardingMotion; chỉnh điều kiện lên xe: TileHuman.Boarding.
- Chỉnh quy tắc tốc độ: HumanSpeedPolicy; chỉnh kiểm tra tường khi đi: Motor và grid.
- Thêm bước mô phỏng phải xác định rõ vị trí trong HumanSimulation và giữ snapshot nhất quán.
- Các partial còn lại vẫn là một class dùng chung dữ liệu; chưa phải mọi hệ thống đều độc lập.
- Loại xe mới, booster, khóa slot và giấu màu chưa được triển khai. Chúng nên gọi API gameplay có kiểm tra reservation/slot thay vì sửa trực tiếp dữ liệu mô phỏng.

## Kiểm tra đã thực hiện

- Biên dịch runtime và Editor riêng: đạt.
- Biên dịch không có UNITY_EDITOR và ENABLE_PROFILER: đạt.
- 311 assertion chạy trực tiếp trên code HumanBoardingMotion và HumanSpeedPolicy bằng managed runtime: đạt (nhún đứng yên, clock bay, điểm đáp, chia nhỏ timestep, tốc độ nhanh hơn và reset).
- Menu Tools → Bus Puzzle → Validate Crowd Pipeline đã bổ sung kiểm tra generation registry và các module mới; chưa chạy menu này trong Unity phiên làm việc này.
- Chưa chạy Play Mode, Burst thực tế hoặc đo FPS điện thoại.
