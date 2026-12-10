# HƯỚNG DẪN DỰNG NHANH — CYBER BLOCK BLAST 8x8 (UNITY 6 + WEBGL)

## 1. Cấu trúc thư mục dự án

Copy toàn bộ thư mục `Assets/_Project/` vào dự án **Unity 6** (đã cài sẵn `com.unity.ugui` / TextMeshPro Essentials):

```text
Assets/_Project/
├── ScriptableObjects/Shapes/          # 8 asset BlockShapeData mẫu (đã gắn GUID chuẩn)
│   ├── Shape_01_Single1x1.asset
│   ├── Shape_02_BarH1x3.asset
│   ├── Shape_03_BarV1x4.asset
│   ├── Shape_04_CornerL3x2.asset
│   ├── Shape_05_Square2x2.asset
│   ├── Shape_06_Square3x3.asset
│   ├── Shape_07_TShape3x2.asset
│   └── Shape_08_CornerSmall2x2.asset
└── Scripts/
    ├── Core/
    │   ├── CellState.cs               # Struct CellState, ActiveShapeEntry, PreviewResult (bitmask 64-bit), PlacementResult
    │   └── GridManager.cs             # Logic lưới 8x8 thuần túy (CellState[8,8]), không phụ thuộc Unity UI
    ├── ScriptableObjects/
    │   └── BlockShapeData.cs          # ScriptableObject định nghĩa khối + cache 4 góc xoay 90° (0 GC)
    ├── Gameplay/
    │   ├── GridCellView.cs            # Ô hiển thị tái sử dụng (Empty/Occupied/Ghost/Clear-Highlight/Flash)
    │   ├── GridBoardView.cs           # Quản lý pool 64 ô lưới + chuyển đổi tọa độ + bitmask diff 0-GC
    │   ├── DraggableBlock.cs          # Kéo thả uGUI (IBeginDrag/IDrag/IEndDrag) + pool 9 ô con (0 GC)
    │   ├── TrayManager.cs             # Khay 3 khối, tự động nạp mới, 2 kỹ năng Rotate 90° & New Tray
    │   └── GameController.cs          # Điều phối vòng đời trận đấu qua C# events
    ├── Services/
    │   └── OnlineLeaderboardManager.cs # Async/await Unity 6 Awaitable (WebGL-safe): UGS / REST API / Local Top 10
    ├── UI/
    │   ├── FloatingTextItem.cs        # Pool chữ bay Combo/Điểm (không dùng Coroutine, 0 GC)
    │   ├── LeaderboardRowView.cs      # Dòng Top 10 tái sử dụng in-place
    │   └── PuzzleHUDManager.cs        # Điểm, Best (PlayerPrefs), Combo, Top 10 Online, Game Over
    └── Editor/
        └── CyberBlockBlastSetupEditor.cs # Menu Editor dựng nhanh 1-click
```

---

## 2. Dựng nhanh bàn cờ 8x8 trong 10 giây (Cách 1 — Khuyên dùng)

1. Mở Unity 6, đảm bảo dự án có sẵn gói `com.unity.ugui`, `com.unity.modules.unitywebrequest` (trong `Packages/manifest.json`) và đã import **TextMeshPro Essentials** (`Window > TextMeshPro > Import TMP Essential Resources`).
2. Tạo hoặc mở một Scene trống (`File > New Scene > 2D (Built-in / URP)`).
3. Trên thanh menu Unity Editor, chọn:
   - **`Cyber Block Blast > 1. Generate 8 Sample BlockShapeData Assets`** (tạo hoặc đồng bộ lại 8 asset mẫu nếu bạn không copy kèm file `.meta`).
   - **`Cyber Block Blast > 2. Quick Setup 8x8 Scene & UI`**
4. Nhấn **Play** để chơi thử ngay (hệ thống mặc định tự fallback sang Local Top 10 nếu chưa điền URL REST hoặc chưa bật UGS).

---

## 3. Dựng bàn cờ 8x8 thủ công trong Inspector (Cách 2)

Nếu bạn muốn tự thiết kế UI/Sprite Cyber Neon riêng:

1. **Tạo `Systems` GameObject** (ngoài Canvas):
   - Gắn `GridManager`, `OnlineLeaderboardManager`, `GameController`.
2. **Tạo `Canvas`** (`Screen Space - Overlay`, `CanvasScaler`: `Scale With Screen Size`, `1080x1920`, `Match = 0.5`) và `EventSystem` (dùng `InputSystemUIInputModule` trên Unity 6 Input System hoặc `StandaloneInputModule` nếu dùng Legacy Input).
3. **Dựng bàn cờ 8x8 (`BoardFrame`)**:
   - Tạo `RectTransform` kích thước `880 x 880` (`pivot = 0.5, 0.5`), tạo child `CellsContainer` kích thước `824 x 824`.
   - Gắn `GridBoardView` vào `BoardFrame`, kéo `GridManager` và `CellsContainer` vào Inspector.
   - Đặt `Cell Size = 96`, `Cell Spacing = 8`. Không cần dùng `GridLayoutGroup` để tránh Canvas rebuild khi chơi — `GridBoardView` tự sinh & định vị đúng 64 ô `(0,0)` dưới-trái đến `(7,7)` trên-phải một lần duy nhất trong `Awake()`.
4. **Dựng khay 3 khối (`BottomTray`)**:
   - Tạo 3 `RectTransform` con (`TraySlot_0`, `TraySlot_1`, `TraySlot_2`), mỗi slot chứa 1 child gắn `CanvasGroup`, `Image` (alpha = 0, `Raycast Target = true` làm vùng chạm rộng) và `DraggableBlock`.
   - Gắn `TrayManager` lên `BottomTray`, kéo 3 `DraggableBlock`, `GridManager`, `GridBoardView`, một `DragLayer` full-screen (nằm trên Board & Tray), và kéo cả 8 asset `BlockShapeData` vào `Shape Pool`.
5. **Dựng HUD & Game Over (`PuzzleHUDManager`)**:
   - Gắn `PuzzleHUDManager`, kéo các `TMP_Text`, `Button` (Rotate 90°, New Tray, Top 10, Play Again, Submit), `TMP_InputField`, `FloatingTextLayer` (full-screen, không raycast) và `LeaderboardRowsContainer` (có `VerticalLayoutGroup`).
6. **Gắn `GameController`**:
   - Kéo đủ 5 thành phần (`GridManager`, `GridBoardView`, `TrayManager`, `PuzzleHUDManager`, `OnlineLeaderboardManager`) vào `GameController`.

---

## 4. Cấu hình Online Leaderboard tương thích WebGL

### Tùy chọn A: Unity Gaming Services (UGS) Leaderboards (Unity 6)
1. Mở **Package Manager** (`+ > Add package by name`) và cài 3 gói:
   - `com.unity.services.core`
   - `com.unity.services.authentication`
   - `com.unity.services.leaderboards`
2. Liên kết dự án với Unity Cloud (`Edit > Project Settings > Services`) và tạo một Leaderboard trong **Unity Dashboard** (ví dụ ID: `cyber_block_blast_highscores`, Sort Order: `High to low`, Update Type: `Keep best`).
3. Chạy menu **`Cyber Block Blast > 3. Toggle UGS_LEADERBOARDS Define Symbol`** để bật ký hiệu biên dịch `UGS_LEADERBOARDS` (hoặc thêm thủ công vào `Project Settings > Player > Scripting Define Symbols`).
4. Chọn `OnlineLeaderboardManager` trong Inspector:
   - `Backend Mode = UnityGamingServices`
   - `Ugs Leaderboard Id = cyber_block_blast_highscores`
   - *Lưu ý bảo mật Production:* Để chống gian lận điểm phía client, bạn có thể chuyển lời gọi `AddPlayerScoreAsync` sang một **UGS Cloud Code C# Module (`.ccmu`)** ở server.

### Tùy chọn B: Custom REST API (WebGL-safe `UnityWebRequest` + `Awaitable`)
1. Chọn `Backend Mode = RestApi` trên `OnlineLeaderboardManager`.
2. Điền `Rest Base Url` (ví dụ `https://api.yourdomain.com`) và `Api Key` (nếu có).
3. Contract JSON mặc định:
   - **`POST /api/leaderboard/scores`**:
     ```json
     { "playerId": "a1b2c3d4e5f6", "playerName": "CyberPilot", "score": 4250 }
     ```
   - **`GET /api/leaderboard/top?limit=10`** (hỗ trợ cả mảng JSON `[...]` lẫn object `{"entries":[...]}`):
     ```json
     {
       "entries": [
         { "rank": 1, "playerId": "a1b2c3d4e5f6", "playerName": "CyberPilot", "score": 4250 }
       ]
     }
     ```
4. **Lưu ý WebGL CORS:** Máy chủ REST phải trả về header `Access-Control-Allow-Origin` cho domain chứa bản build WebGL.

---

## 5. Checklist tối ưu 0-GC & WebGL

- **0 GC trong `OnDrag`:** `GridManager.EvaluatePreview` dùng `readonly struct PreviewResult` + bitmask `ulong` 64-bit; `DraggableBlock` dirty-check tọa độ ô trước khi gọi preview; `GridBoardView` chỉ cập nhật đúng những ô nằm trong `_activePreviewDirtyMask | newMask`.
- **Không dùng `Coroutine` / `Instantiate` / `Destroy` khi chơi:** 64 ô bàn cờ, 9 ô con/khối trong khay, 8 chữ bay Combo (`FloatingTextItem`) và 10 dòng bảng xếp hạng (`LeaderboardRowView`) đều được khởi tạo 1 lần và tái sử dụng toàn bộ phiên chơi.
- **Số điểm không cấp phát chuỗi:** `PuzzleHUDManager` và `LeaderboardRowView` dùng bộ đệm `char[]` tái sử dụng + `TMP_Text.SetCharArray(...)` để hiển thị dấu phẩy hàng nghìn (`1,234,560`) với 0 byte GC (tránh lỗi `TMP_Text.SetText` không hỗ trợ specifier `{0:N0}` chuẩn .NET).
- **WebGL Single-Threaded Safe:** `OnlineLeaderboardManager` không dùng `HttpClient`, `Task.Run` hay `Task.Delay`; toàn bộ request chờ trên main loop bằng `UnityWebRequest` + Unity 6 `Awaitable.NextFrameAsync(destroyCancellationToken)`.
