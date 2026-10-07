# Phân loại script BusPuzzleClone

## Gameplay và dữ liệu

| Nhóm | Script | Trách nhiệm |
|---|---|---|
| Vòng đời game | `GameManager`, `GameState`, `GameSpeed` | Chuyển màn, tải lại level, thắng/thua và thời gian game. |
| Điều phối level | `LevelManager`, `Level` | Tạo level, xử lý chọn xe, gọi Human theo wave, kiểm tra hoàn tất/kẹt. |
| Dữ liệu | `LevelData`, `CarData`, `CarLineData` | Cấu hình bản đồ, màu, ghế và hàng xe; kiểm tra dữ liệu đầu vào. |
| Cấu hình dùng chung | `GlobalColorConfig`, `GameColorEntry`, `GlobalPrefabConfig`, `GlobalCurveConfig`, `GlobalStringConfig` | Material, prefab, đường cong rời bãi, tên animation/layer. |

## Xe và slot

| Script | Trách nhiệm |
|---|---|
| `Car` | Ghế, đặt chỗ, nhận Human, vòng đời đỗ/rời bãi; gọi cửa, số và audio ở các mốc gameplay. |
| `CarLocalMovement`, `ICarMoveState` | Chuyển trạng thái di chuyển, khoảng cách trong hàng và cập nhật khói. |
| `CarInQueueState` | Tiến lên trong hàng và dừng sau xe trước. |
| `CarMovingToSlotState` | Đường cong vào slot, hướng xe, mốc phát tiếng phanh sớm và báo đã đến. |
| `CarDrivingAwayState` | Lùi vòng cung, chạy ra ngoài và báo kết thúc. |
| `CarVisual` | Brake, Block, Rumbling, Parking, độ nghiêng và nhịp va chạm Block. |
| `DoorVisual` | Chạy Open/Close, giữ cửa mở và reset cửa khi tái sử dụng. |
| `CarNumber` | Cập nhật TextMeshPro 3D; để trống khi số không dương. |
| `CarMagnet` | Vùng nhận Human, bắt đầu nhảy lên xe và hiệu ứng boarding. |
| `CarLine`, `CarLineContainer` | Thứ tự xe, vị trí các hàng, trả xe/hàng về pool khi dọn level. |
| `WaitSlot`, `WaitSlotContainer` | Giữ/chuyển giao xe trong slot, sắp xếp slot, cảnh báo và hiệu ứng hoàn tất. |

## Human

| Nhóm | Script | Trách nhiệm |
|---|---|---|
| Vòng đời | `TileHuman`, `TileHumanContainer`, `IHumanState`, `IdleState`, `RunState` | Trạng thái chờ/chạy/boarding, đăng ký grid, đếm người và pooling. |
| Tìm đường | `HumanNavigationGrid`, `HumanGridPathfinder`, `HumanPathGuide` | Ô bị chặn, cache đường đi, waypoint và chuyển sang đi trực tiếp khi không có Wall. |
| Bố cục | `HumanGridLayout` | Chia vùng MapBase thành size × size ô; tính vị trí, chiều rộng/dài ô và scale Human vừa ô. Runtime và preview dùng chung. |
| Né | `HumanAvoidanceSensor`, `HumanSteeringSolver` | Dò vật cản/overlap, thử bước thoát và chấm điểm hướng né. |
| Di chuyển | `HumanLocalMovement`, `HumanMovementMotor` | Điều phối cooldown/thoát overlap; tốc độ, quay và bước di chuyển. |

| Hỗ trợ | `HumanMovementContext`, `HumanMovementMath`, `HumanMovementDebug` | Dữ liệu chung, phép tính và hiển thị đường dò trong Scene; không ghi Console. |
| Hiển thị | `HumanVisual`, `HumanName` | Animation người và nhãn You. |

Prefab Human gắn các component di chuyển riêng, do HumanLocalMovement điều phối. HumanAvoidanceJobs gom lượt quét thành batch Jobs/Burst; kết quả được áp dụng trước HumanVisual. HumanMovementContext chỉ giữ tham chiếu và trạng thái chung.

### Pipeline đám đông

- `HumanUpdateManager`: tick Human đang chạy/boarding, gọi batch né, batch chuyển động rồi lấy mẫu hiển thị; visual Idle ổn định được ngủ và đánh thức khi đổi trạng thái/GameSpeed.
- `HumanAvoidanceJobs`: một mảng vị trí/ID chung trong batch, mỗi Human giữ dải chỉ số hàng xóm; Burst tính separation, push và điểm crowd. Batch phía trước quyết định có cần thử hướng hay không.
- `HumanPhysicsBatch`: batch các hướng né rồi các hướng tách ngang. Main thread xử lý grid trong lúc SpherecastCommand chạy. Collider cần bỏ qua dùng lại phép cast nhiều hit để không bỏ sót Wall phía sau.
- `HumanGridPathfinder`: trường khoảng cách BFS dùng chung theo đích, grid version và bounds. Human dựng waypoint bằng cách đi xuống trường khoảng cách; A* còn dùng cho đích bị chiếm có ngoại lệ riêng cho Human.
- `HumanMotionJobs`: Burst tính hướng, tăng tốc, giới hạn waypoint/vật cản và góc quay; chỉ ghi Transform sau khi tất cả kết quả hoàn tất và kiểm tra vòng đời. Boarding vẫn do TileHuman quản lý.
- `HumanMovementMotor`: giữ trạng thái tốc độ, vị trí dự kiến và kiểm tra an toàn; không ghi root giữa vòng lặp đám đông. Điểm bắt đầu cast bao gồm bước push dự kiến đã được kiểm tra.

`Apply Transforms In Job` trên HumanUpdateManager mặc định tắt: phần tính toán vẫn chạy Job, phần ghi root dùng SetPositionAndRotation trên main thread. Bật để đo so sánh Transform Job; các Human chung root không được đảm bảo phân phối việc ghi Transform trên nhiều worker. Không tách hierarchy hay sửa prefab để ép chạy song song.

Các marker Profiler: `Human.Avoidance.Batch`, `Human.Physics.DirectionBatch`, `Human.Path.SharedDistanceField`, `Human.Motion.Compute`, `Human.Motion.ApplyMainThread`, `Human.Motion.ApplyTransformJob`. Đo sau warm-up, cùng level/số Human trên điện thoại; không suy ra FPS từ thời gian biên dịch C#.

Menu `Tools/Bus Puzzle/Validate Crowd Pipeline` chạy kiểm tra trong scene tạm (ngoài Play Mode), báo cáo ở `%TEMP%/BusPuzzleCrowdValidation.txt`: đường bị chặn/mở, nhiều điểm đầu chung đích, mở rộng bounds, giới hạn bước/quay, startup, Job crowd với chỉ số chung, batch Physics và hai chế độ ghi Transform, từ chối kết quả cũ sau Stop.

Kích thước vùng Human lấy từ BoxCollider của MapBase (size, center và Transform scale), không dùng distance của LevelData. Ô có thể là chữ nhật; Human giữ tỷ lệ đồng đều, collider chiếm tối đa 95% cạnh giới hạn của ô. HumanMapPainterWindow.Preview dùng cùng HumanGridLayout để hiển thị đúng vị trí và kích thước khi chạy.

## UI, dịch vụ và Editor

- `UIManager`, `UICanvas`, `CvMain`, `CvGameplay`, `CvLoad`, `CvSetting`, `CvVictory`, `CvLose`, `CvFail`, `ButtonPressScale`: hiển thị màn hình và xử lý nút. Win/Lose SFX được gọi trong `Open()` của UI kết quả. Các callback đang gắn trong prefab được giữ lại.
- `AudioManager`: clip, nguồn phát, bật/tắt âm thanh và CarDrive riêng cho từng xe.
- `EffectManager`: khói và particle hoàn tất slot.
- `SimplePool`, `Singleton`, `ComponentCache`, `CubeVisual`: tiện ích dùng chung. Không đưa logic quyết định thắng/thua hoặc gọi Human vào nhóm này.
- `CameraAutoFit`, `CameraBound`: vùng nhìn và căn camera.
- `HumanMapPainterWindow` cùng các phần `Cars`/`Scene`, `CarColumnDraft`, `CarLayoutValidation`, `ImagePaletteConverter`: công cụ tạo và kiểm tra level trong Editor.
- `GlobalConfigSetup`, `GlobalConfigValidation`, `GlobalColorConfigInspector`, `PaletteMaterialGenerator`: thiết lập/kiểm tra cấu hình và tạo material trong Editor.
- `TutorialInfo` và `VFXPACK_IMPACT_WALLCOEUR_FreeVersion`: tài liệu/công cụ demo đi kèm asset; không tham gia điều phối gameplay. Log Console trong TutorialInfo đã được bỏ.

## Những phần đã dọn

- Xóa `CarBumpState`, `UnityPool` và `BaseBooster` không còn tham chiếu; xóa kèm `.meta` sau khi kiểm tra scene/prefab.
- Bỏ log Console, các khối `Logging disabled`, biến chỉ phục vụ log và hàm Warning không làm gì.
- Bỏ setting đâm xe bằng code cũ, tốc độ xoay xe không dùng, curve xoay Human không dùng, palette/TextMesh cũ và các callback UI cũ không có liên kết.
- Bỏ phép tính penetration có kết quả không được sử dụng; bỏ nhánh giảm tốc đám đông luôn nhận số lượng 0. Giữ nguyên chấm điểm né đám đông.
- Bỏ dữ liệu Level chỉ được ghi mà không được đọc, số slot tối đa chưa sử dụng và sự kiện trạng thái không có bên đăng ký.
- Sửa dọn hàng xe/pooling, tránh tạo lặp parking pad, bỏ spawn Human cho ô trống và đặt cờ khởi tạo UIManager sau khi nạp prefab.

## Phạm vi kiểm chứng

Đã kiểm tra tham chiếu code và các liên kết Unity Event trong asset, và biên dịch runtime/Editor với thư viện Unity của dự án. Kiểm tra này không thay thế Play Mode hoặc đo hiệu năng trên điện thoại.

Cần kiểm tra trực tiếp: tải lại level nhiều lần, chọn xe bị chặn, đỗ/rời slot, cửa, âm thanh, dispatch Human ở lối hẹp và màn hình Win/Lose.
