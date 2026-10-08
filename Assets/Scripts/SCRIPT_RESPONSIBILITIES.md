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

- Grid/navigation, spawn, wave selection and boarding remain in their existing components.
- HumanPathGuide supplies preferred directions from the shared grid paths. Reached waypoints advance immediately; expensive route visibility refreshes run at most every 0.1 game seconds unless the grid/goal changes or a waypoint is reached. Successful route recovery no longer resets the motor.
- HumanSteeringSolver now contains only ORCA settings (same component GUID retained for prefab compatibility): timeHorizon, neighbourDistance, maxNeighbours (1–32), agentRadius. Distances scale with the spawned Human root, including parent scale.
- HumanNeighbourGrid supplies one spatial snapshot per physics step. Nearest neighbours are selected deterministically before the job.
- HumanAvoidanceJobs runs HumanOrcaMath in Burst jobs each physics step, including the first departure step. Each moving Human takes half of the pairwise correction. The 2D linear program selects a velocity closest to the preferred velocity, with a bounded fallback for infeasible dense/overlapping cases.
- HumanAvoidanceSensor now handles static Wall/grid safety only. Idle Humans remain Walls. Physics runs on the main thread, separate from the numerical ORCA solve. Nearby static collider surfaces now supply local velocity half-planes before the ORCA solve. These have priority over moving-agent constraints. This is a local closest-surface approximation, not full polygon-obstacle ORCA; a final Physics/grid step check remains. Wall-limited preferred or actual steps wake route guidance on the next tick, throttled until position or grid changes; grid changes already clear failed-route retry timers. Dense corner cases still require Play Mode testing.
- HumanMovementMotor ramps preferred walking speed, accepts the ORCA velocity without post-smoothing its heading, checks its actual step against static obstacles, and queues movement. Old directional sampling, separation, soft push, escape sampling, cast cache, and slowdown settings have been removed. HumanPhysicsBatch was retired.
- HumanMotionJobs/HumanMotionMath apply the safe displacement and smooth facing. Velocity published to the next ORCA snapshot is the actual committed displacement per game second. Lifecycle/version checks reject stale results after Stop/boarding/pooling.
- HumanUpdateManager orders simulation, ORCA, motion, then visual sampling. Transform Job application remains optional and off by default.

Profiler markers: Human.ORCA.Batch, Human.Path.SharedDistanceField, Human.Motion.Compute, Human.Motion.ApplyMainThread, Human.Motion.ApplyTransformJob.

ORCA formulation reference: https://gamma-web.iacs.umd.edu/ORCA/

Tools/Bus Puzzle/Validate Crowd Pipeline contains grid, ORCA pair, static cast, motion and stale-commit checks in a temporary scene. Compilation and standalone numeric tests do not validate Unity Burst execution, native Physics, Play Mode or mobile FPS. Test narrow exits, parallel rows, opposing traffic, boarding and level reload on device.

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
- Bỏ phép tính penetration có kết quả không được sử dụng; bỏ nhánh giảm tốc đám đông luôn nhận số lượng 0. Chấm điểm né đám đông sau đó đã được thay bằng ORCA.
- Bỏ dữ liệu Level chỉ được ghi mà không được đọc, số slot tối đa chưa sử dụng và sự kiện trạng thái không có bên đăng ký.
- Sửa dọn hàng xe/pooling, tránh tạo lặp parking pad, bỏ spawn Human cho ô trống và đặt cờ khởi tạo UIManager sau khi nạp prefab.

## Phạm vi kiểm chứng

Đã kiểm tra tham chiếu code và các liên kết Unity Event trong asset, và biên dịch runtime/Editor với thư viện Unity của dự án. Kiểm tra này không thay thế Play Mode hoặc đo hiệu năng trên điện thoại.

Cần kiểm tra trực tiếp: tải lại level nhiều lần, chọn xe bị chặn, đỗ/rời slot, cửa, âm thanh, dispatch Human ở lối hẹp và màn hình Win/Lose.


### Flow Field / ORCA review fixes

- Flow Field caches a local target, recalculates the heading from current position each tick, and invalidates on current-cell changes. An occupied own start returns its verified adjacent escape cell; same-cell goals retain their actual target direction. Every selected segment is checked against the grid.
- Avoidance captures all active request agents and their complete Wall half-plane sets before neighbour selection. Neighbour data references this batch snapshot by index; no aggregate Wall normal is used.
- Pair responsibility is based on the feasible fraction of the actual velocity correction against each agent's Wall planes and speed limit. Reciprocal pairs use common horizon/recovery settings and complementary shares. A one-sided neighbour selection takes full responsibility. This is not a multi-iteration domino pressure solver; following response propagates through actual velocities on subsequent simulation steps.
- Following only considers a narrow lane ahead and aligned or stationary leaders, using longitudinal speed and lateral footprint clearance. Crossing/opposing traffic remains ORCA's responsibility. Actual overlap explicitly disables minSpeed even if the linear program is feasible.
- Added numeric tests for complementary shares, reversed pair order, opposing walls, tangential freedom, adjacent lanes and crossing traffic. Unity validation also includes verified Flow Field exits and same-cell targets.
