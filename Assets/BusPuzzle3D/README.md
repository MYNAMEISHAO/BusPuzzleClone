# Bus Puzzle 3D — authored level layout
Use Bus Puzzle 3D > Play Demo. The Level prefab and Demo3D scene contain Navigation/floor, Human Map/map base, Car Lines, Wait Slots and three WaitSlot pads. Edit these objects in the prefab Inspector; they are not created by LoadLevel.

LoadGame -> LevelManager reuses scene Level -> Level.OnInit resets dynamic objects -> existing TileHumanContainer spawns people; new CarLine objects spawn their Cars and register with the existing CarLineContainer. Restart preserves the same Level and floors/containers. WaitSlotContainer activates authored slots; add slots to the prefab before increasing maxSlot.

LevelNavigation builds navigation once on the existing floor in a loaded Play Mode scene. It does not create floor geometry. Idle people disable their NavMeshAgent and enable a carving NavMeshObstacle. RunState disables the obstacle immediately, waits at least two frames for carving removal and a small local NavMesh sample, then enables the agent with high-quality avoidance toward its reserved car. State changes remain simultaneous; physical starts may differ while NavMesh updates. Agent and obstacle are never enabled together. LateUpdate captures eligibility once, then changes all eligible people to RunState in the same frame, limited by unreserved seats. Newly vacated cells affect the next frame.

Editor validation no longer auto-creates a hidden temporary scene or bakes NavMesh on reload. Upgrade Authored Level Layout migrates the demo prefab and scene (no NavMesh bake in prefab stage). It preserves existing scene edits by refusing to save a dirty open demo scene; save it and run the menu again if necessary.

The authored floor/camera/layout fit the supplied 8x8 level. Adjust them in the prefab/scene for larger boards.

