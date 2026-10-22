# Cấu trúc script sau khi tách vai trò

Phạm vi: 19 script trên 200 dòng trong `Assets/Scripts`. Các script nhỏ có sẵn được giữ nguyên. Mỗi file thuộc nhóm vừa tách có 51–199 dòng, tính cả comment và dòng trống.

## Cách bảo trì

- File gốc giữ tên class, các field và thuộc tính Inspector; GUID của file gốc giữ nguyên.
- Trong HumanTile, file được nhóm theo vai trò (Boarding, Movement/Locomotion, Movement/Avoidance...). Các phần partial giữ tên `TênClass.VaiTrò.cs`; xem HumanTile/README.md để tìm vị trí mới.
- Đây là `partial class`: các phần cùng được biên dịch thành một class. Không gắn file partial lên GameObject và không tạo component mới.
- Thêm logic vào phần đúng vai trò. Khi một vai trò cần dữ liệu hoặc kiểm thử độc lập, cân nhắc tách thành lớp cộng tác thay vì tiếp tục mở rộng partial.
- Không di chuyển field có initializer giữa các phần nếu chưa kiểm tra thứ tự khởi tạo. Các field hiện vẫn ở file gốc theo thứ tự cũ.
- Đợt chia partial giữ nguyên thuật toán và dữ liệu serialized. Các module độc lập bổ sung sau đó được mô tả trong ARCHITECTURE.md; bảng số dòng bên dưới đã cập nhật theo code hiện tại.

## Vị trí chức năng thường sửa

| Chức năng | File |
|---|---|
| Nhún, bay vào xe và thời gian bay | `BaseGame/HumanTile/Boarding/TileHuman.Boarding.cs` |
| Kết thúc/hủy boarding, khôi phục collider | `BaseGame/HumanTile/Boarding/TileHuman.BoardingLifecycle.cs` |
| Gia tốc, giảm tốc và cua Human | `BaseGame/HumanTile/Movement/Locomotion/HumanMovementMotor.Steering.cs` |
| Animation Human | `BaseGame/HumanTile/Visual/Animation/HumanVisual.Animation.cs` |
| Bóng Human | `BaseGame/HumanTile/Visual/Effects/HumanVisual.Shadow.cs` |
| Flow field và cập nhật lan | `BaseGame/HumanTile/Grid/FlowField/` |
| ORCA: chụp dữ liệu, hàng xóm và solver | `BaseGame/HumanTile/Movement/Avoidance/Jobs/` |
| Xe lùi và rời slot (đã dưới 200 dòng) | `BaseGame/Car/CarState/CarDrivingAwayState.cs` |

## Số dòng từng file

### Level

Trước khi tách: **398 dòng**.

| File (tính từ Assets/Scripts) | Số dòng |
|---|---:|
| `BaseGame/Level.cs` | 132 |
| `BaseGame/Level/Level.Input.cs` | 141 |
| `BaseGame/Level/Level.Dispatch.cs` | 183 |

### HumanBakedAnimationWindow

Trước khi tách: **286 dòng**.

| File (tính từ Assets/Scripts) | Số dòng |
|---|---:|
| `Editor/HumanBakedAnimationWindow.cs` | 104 |
| `Editor/HumanBakedAnimationWindow/HumanBakedAnimationWindow.Baking.cs` | 191 |

### HumanMapPainterWindow

Trước khi tách: **586 dòng**.

| File (tính từ Assets/Scripts) | Số dòng |
|---|---:|
| `Editor/HumanMapPainterWindow.cs` | 141 |
| `Editor/HumanMapPainterWindow/HumanMapPainterWindow.Controls.cs` | 106 |
| `Editor/HumanMapPainterWindow/HumanMapPainterWindow.Painting.cs` | 156 |
| `Editor/HumanMapPainterWindow/HumanMapPainterWindow.PreviewLifecycle.cs` | 108 |
| `Editor/HumanMapPainterWindow/HumanMapPainterWindow.Persistence.cs` | 125 |

### GameManager

Trước khi tách: **311 dòng**.

| File (tính từ Assets/Scripts) | Số dòng |
|---|---:|
| `Manager/GameManager.cs` | 127 |
| `Manager/GameManager/GameManager.Loading.cs` | 148 |
| `Manager/GameManager/GameManager.LoseFlow.cs` | 66 |

### Car

Trước khi tách: **298 dòng**.

| File (tính từ Assets/Scripts) | Số dòng |
|---|---:|
| `BaseGame/Car/Car.cs` | 150 |
| `BaseGame/Car/Car/Car.Boarding.cs` | 117 |
| `BaseGame/Car/Car/Car.Lifecycle.cs` | 89 |

### CarLocalMovement

Trước khi tách: **288 dòng**.

| File (tính từ Assets/Scripts) | Số dòng |
|---|---:|
| `BaseGame/Car/CarLocalMovement.cs` | 140 |
| `BaseGame/Car/CarLocalMovement/CarLocalMovement.Queue.cs` | 78 |
| `BaseGame/Car/CarLocalMovement/CarLocalMovement.Lifecycle.cs` | 104 |

### CarVisual

Trước khi tách: **376 dòng**.

| File (tính từ Assets/Scripts) | Số dòng |
|---|---:|
| `BaseGame/Car/CarVisual.cs` | 177 |
| `BaseGame/Car/CarVisual/CarVisual.Movement.cs` | 87 |
| `BaseGame/Car/CarVisual/CarVisual.Impact.cs` | 109 |
| `BaseGame/Car/CarVisual/CarVisual.Reset.cs` | 64 |

### HumanCrowdValidation

Trước khi tách: **421 dòng**.

| File (tính từ Assets/Scripts) | Số dòng |
|---|---:|
| `BaseGame/HumanTile/Validation/HumanCrowdValidation.cs` | 119 |
| `BaseGame/HumanTile/Validation/HumanCrowdValidation.Navigation.cs` | 140 |
| `BaseGame/HumanTile/Validation/HumanCrowdValidation.Orca.cs` | 121 |
| `BaseGame/HumanTile/Validation/HumanCrowdValidation.Motion.cs` | 113 |

### SimplePool

Trước khi tách: **390 dòng**.

| File (tính từ Assets/Scripts) | Số dòng |
|---|---:|
| `Extensions/Pooling/SimplePool.cs` | 125 |
| `Extensions/Pooling/SimplePool/SimplePool.Instances.cs` | 179 |
| `Extensions/Pooling/SimplePool/SimplePool.Spawning.cs` | 114 |

### TileHuman

Trước khi tách: **527 dòng**.

| File (tính từ Assets/Scripts) | Số dòng |
|---|---:|
| `BaseGame/HumanTile/Controller/TileHuman.cs` | 164 |
| `BaseGame/HumanTile/Controller/TileHuman.Lifecycle.cs` | 96 |
| `BaseGame/HumanTile/Movement/Coordination/TileHuman.Movement.cs` | 104 |
| `BaseGame/HumanTile/Boarding/TileHuman.Boarding.cs` | 105 |
| `BaseGame/HumanTile/Boarding/TileHuman.BoardingLifecycle.cs` | 81 |

### HumanGridPathfinder

Trước khi tách: **533 dòng**.

| File (tính từ Assets/Scripts) | Số dòng |
|---|---:|
| `BaseGame/HumanTile/Grid/FlowField/HumanGridPathfinder.cs` | 99 |
| `BaseGame/HumanTile/Grid/FlowField/HumanGridPathfinder.Integration.cs` | 131 |
| `BaseGame/HumanTile/Grid/FlowField/HumanGridPathfinder.Incremental.cs` | 89 |
| `BaseGame/HumanTile/Grid/FlowField/HumanGridPathfinder.Targets.cs` | 148 |
| `BaseGame/HumanTile/Grid/FlowField/HumanGridPathfinder.LookAhead.cs` | 116 |

### HumanGridWallQuerry

Trước khi tách: **273 dòng**.

| File (tính từ Assets/Scripts) | Số dòng |
|---|---:|
| `BaseGame/HumanTile/Grid/Obstacles/HumanGridWallQuerry.cs` | 130 |
| `BaseGame/HumanTile/Grid/Obstacles/HumanGridWallQuery.Collection.cs` | 92 |
| `BaseGame/HumanTile/Grid/Obstacles/HumanGridWallQuery.Candidates.cs` | 86 |

### HumanNavigationGrid

Trước khi tách: **331 dòng**.

| File (tính từ Assets/Scripts) | Số dòng |
|---|---:|
| `BaseGame/HumanTile/Grid/Navigation/HumanNavigationGrid.cs` | 155 |
| `BaseGame/HumanTile/Grid/Navigation/HumanNavigationGrid.Traversal.cs` | 130 |
| `BaseGame/HumanTile/Grid/Navigation/HumanNavigationGrid.StaticWalls.cs` | 82 |

### HumanAvoidanceJobs

Trước khi tách: **505 dòng**.

| File (tính từ Assets/Scripts) | Số dòng |
|---|---:|
| `BaseGame/HumanTile/Movement/Avoidance/Jobs/HumanAvoidanceJobs.cs` | 141 |
| `BaseGame/HumanTile/Movement/Avoidance/Jobs/HumanAvoidanceJobs.Capture.cs` | 150 |
| `BaseGame/HumanTile/Movement/Avoidance/Jobs/HumanAvoidanceJobs.Neighbours.cs` | 160 |
| `BaseGame/HumanTile/Movement/Avoidance/Jobs/HumanAvoidanceJobs.Routes.cs` | 52 |
| `BaseGame/HumanTile/Movement/Avoidance/Jobs/HumanAvoidanceJobs.Solver.cs` | 64 |

### HumanCongestionRoute

Trước khi tách: **345 dòng**.

| File (tính từ Assets/Scripts) | Số dòng |
|---|---:|
| `BaseGame/HumanTile/Movement/Congestion/HumanCongestionRoute.cs` | 84 |
| `BaseGame/HumanTile/Movement/Congestion/HumanCongestionRoute.Crowd.cs` | 124 |
| `BaseGame/HumanTile/Movement/Congestion/HumanCongestionRoute.Search.cs` | 171 |

### HumanMovementMotor

Trước khi tách: **232 dòng**.

| File (tính từ Assets/Scripts) | Số dòng |
|---|---:|
| `BaseGame/HumanTile/Movement/Locomotion/HumanMovementMotor.cs` | 138 |
| `BaseGame/HumanTile/Movement/Locomotion/HumanMovementMotor.Steering.cs` | 96 |

### HumanOrcaMath

Trước khi tách: **412 dòng**.

| File (tính từ Assets/Scripts) | Số dòng |
|---|---:|
| `BaseGame/HumanTile/Movement/Avoidance/Solver/HumanOrcaMath.cs` | 145 |
| `BaseGame/HumanTile/Movement/Avoidance/Solver/HumanOrcaMath.Constraints.cs` | 155 |
| `BaseGame/HumanTile/Movement/Avoidance/Solver/HumanOrcaMath.Solver.cs` | 133 |

### HumanPathGuide

Trước khi tách: **331 dòng**.

| File (tính từ Assets/Scripts) | Số dòng |
|---|---:|
| `BaseGame/HumanTile/Movement/Pathfinding/HumanPathGuide.cs` | 142 |
| `BaseGame/HumanTile/Movement/Pathfinding/HumanPathGuide.Congestion.cs` | 150 |
| `BaseGame/HumanTile/Movement/Pathfinding/HumanPathGuide.Density.cs` | 70 |

### HumanVisual

Trước khi tách: **532 dòng**.

| File (tính từ Assets/Scripts) | Số dòng |
|---|---:|
| `BaseGame/HumanTile/Visual/HumanVisual.cs` | 197 |
| `BaseGame/HumanTile/Visual/Animation/HumanVisual.Animation.cs` | 193 |
| `BaseGame/HumanTile/Visual/Effects/HumanVisual.Shadow.cs` | 62 |
| `BaseGame/HumanTile/Visual/Effects/HumanVisual.Float.cs` | 85 |
| `BaseGame/HumanTile/Visual/HumanVisual.Lifecycle.cs` | 63 |

## Kiểm tra

- Đối chiếu token của toàn bộ member và thứ tự field initializer trước/sau: 75 lượt so sánh qua các cấu hình preprocessor, đều khớp.
- Biên dịch runtime và Editor riêng biệt: thành công.
- Biên dịch không có UNITY_EDITOR và ENABLE_PROFILER: thành công.
- Chưa chạy Play Mode hoặc đo FPS trên điện thoại.

## Module độc lập bổ sung

Xem [ARCHITECTURE.md](ARCHITECTURE.md) để biết trách nhiệm, phụ thuộc và kiểm tra của các module mô phỏng, boarding và tốc độ.
