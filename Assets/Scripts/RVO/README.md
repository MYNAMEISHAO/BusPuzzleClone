# LEGACY RVO — KHÔNG DÙNG TRONG GAMEPLAY HUMAN

HumanLocalMovement hiện dùng Unity NavMeshAgent + avoidance và NavMeshObstacle carving.

Các file giữ lại để tham khảo:
- Agent.cs: solver ORCA/RVO cũ.
- KdTree.cs: cây tìm hàng xóm của solver cũ.
- Line.cs: kiểu đường ràng buộc.
- Obstacle.cs: dữ liệu vật cản RVO.
- RVOMath.cs: phép tính vector RVO.
- Simulator.cs: simulation RVO cũ.
- Vector2.cs: vector riêng của RVO.
- RVOController.cs: chỉ còn stub giữ reference scene; Awake tự tắt, không DoStep.

Không gọi Simulator từ movement mới.
Controller cũ đầy đủ: Docs/LegacyRVO/RVOController.cs.txt.
Tests/RvoStationary là test LEGACY RVO, không phải test NavMesh.
Không xóa license/copyright của thư viện.
