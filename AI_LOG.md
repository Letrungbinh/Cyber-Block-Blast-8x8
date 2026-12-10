# AI_LOG.md — CYBER BLOCK BLAST 8x8 (UNITY 6 + ONLINE LEADERBOARD)

> **Ngày tạo:** 2026-12-11  
> **Tác giả:** Lê Trung Bình (`n23dcci007@student.ptit.edu.vn`)  
> **Demo WebGL (itch.io):** https://letrungbinh.itch.io/cyber-block-blast-8x8  
> **Mục tiêu:** Xây dựng bộ khung C# sạch, tách bạch logic lưới khỏi giao diện Unity UI, đạt **0 GC allocation** trong lúc kéo thả & VFX, hỗ trợ bảng xếp hạng Online bất đồng bộ tương thích WebGL (Unity 6 `Awaitable`), kèm 15 asset `BlockShapeData` và công cụ dựng/xuất WebGL 1-click.

---

## 0. Quy trình phối hợp Human + AI Coding (AI Collaboration Log)

Nhật ký tóm tắt cách người phát triển điều phối AI qua **7 vòng lặp thực tế** từ bản mẫu kỹ thuật đến bản WebGL Demo hoàn chỉnh:

| Vòng | Chỉ đạo & Phản hồi từ người phát triển | Kết quả triển khai & Kiểm chứng thực tế |
|---|---|---|
| **Vòng 1 — Khung kiến trúc 0-GC** | Đặt rõ yêu cầu tách 6 module (`GridManager` 8×8, `BlockShapeData`, `DraggableBlock`, `TrayManager`, `OnlineLeaderboardManager`, `PuzzleHUDManager`), yêu cầu 0 GC khi kéo thả & ghi log kỹ thuật. | Sinh bộ khung tách lớp, thêm 64-bit bitmask song song `CellState[8,8]`, tự tạo Unity 6 project & kiểm thử `VerifyCoreLogicAndScene()` pass 0 lỗi trên Unity `6000.6.12f1`. |
| **Vòng 2 — Gỡ lỗi môi trường Unity Hub** | Gửi ảnh chụp Unity Hub không thấy dự án mới tạo & không mở được game. | Xác định lockfile cũ & đường dẫn project, hướng dẫn `Add project from disk` mở thành công vào Unity Editor và chạy Play Mode. |
| **Vòng 3 — Nâng cấp mỹ thuật & Luật ăn cột dọc** | Yêu cầu làm giao diện sống động bắt mắt và bổ sung luật ăn điểm cột dọc rõ rệt. | Tạo bộ sprite Synthwave Neon PNG độ nét cao, áp `CyberNeonSkinApplier`, bổ sung tính điểm hàng dọc + thưởng **Cross-Clear (+50)** + sóng sáng lan truyền theo hướng. |
| **Vòng 4 — Rà soát tỷ lệ thực tế qua Screenshot** | Gửi ảnh chụp Game View phát hiện 2 lỗi trực quan: gạch bị bo tròn như viên bi và thanh TopHUD/nền bị kéo dãn trên màn hình rộng. | Truy nguyên do 9-slice border `44px` trên ô `96px`; vẽ lại gạch vuông bo góc sắc nét (`Image.Type.Simple`), gom toàn bộ bố cục vào cột trung tâm `980px`, nền vuông `AspectRatioFitter (EnvelopeParent)`. |
| **Vòng 5 — Màn hình Sảnh Arcade** | Yêu cầu bổ sung màn hình Sảnh chuyên nghiệp có đường dẫn vào/ra trận đấu. | Thêm `LobbyScreenController` với biểu tượng khối Neon chuyển động 0-GC, Hồ sơ Kỷ lục, nhập Tên người chơi, modal Hướng dẫn chơi và nút Home/Về Sảnh 2 chiều. |
| **Vòng 6 — Đợt nâng cấp lớn (#1, #2, #3, #5)** | Chọn triển khai đồng loạt 4 hạng mục ưu tiên: Âm thanh Synthwave, VFX nổ mảnh & laser, Chiều sâu gameplay (Auto-Save `TIẾP TỤC`, 15 khối, Combo 3 lượt, Bom `3×3`), và Việt hóa 100% có dấu. | Bắt lỗi thực tế khi biên dịch (`CyberBlockBlastSetupEditor.cs` lệch tên `DestroyedCellCount`) qua ảnh Console, sửa ngay đạt **0 lỗi / 0 cảnh báo**; bổ sung `GetEffectiveTrayScale()` để thanh `1×5` không tràn ô khay. |
| **Vòng 7 — Tối ưu & Xuất bản WebGL lên itch.io** | Chọn giữ Top 10 nội bộ trước, yêu cầu nút nén `.zip` ngay trong Unity và xuất bản lên itch.io + GitHub. | Thêm `link.xml`, `WebGLRuntimeBootstrap`, template `CyberArcade`, nút build + tự nén `.zip` trong Unity (`CyberWebGLReleaseBuilder`), sửa lỗi enum Unity `6000.6` (`ExplicitlyThrownExceptionsOnly`), đạt bản build WebGL gọn **10.22 MB** và tạo ảnh bìa `630×500`. |

---

## 1. Quyết định kiến trúc & Tách lớp (Separation of Concerns)

| Tầng | Script | Trách nhiệm chính | Phụ thuộc Unity UI? |
|---|---|---|---|
| **Core** | `Core/CellState.cs`, `Core/GridManager.cs` | Quản lý trạng thái bàn cờ `CellState[8,8]`, bitmask 64-bit song song, `CanPlaceShape`, `EvaluatePreview`, đặt khối, xóa đồng thời hàng/cột, hệ số nhân Combo + Multi-Line + All-Clear, `HasAnyValidMove` phát hiện Deadlock. | **KHÔNG** (`0` phụ thuộc `UnityEngine.UI` / `TMPro`) |
| **Data** | `ScriptableObjects/BlockShapeData.cs` | Định nghĩa tọa độ tương đối `List<Vector2Int>`, màu sắc Cyber Neon, trọng số spawn, và cache sẵn 4 góc xoay 90° (`0°/90°/180°/270°`) để xoay không sửa asset gốc và 0 GC. | **KHÔNG** |
| **Gameplay** | `Gameplay/GridCellView.cs`, `Gameplay/GridBoardView.cs`, `Gameplay/DraggableBlock.cs`, `Gameplay/TrayManager.cs`, `Gameplay/GameController.cs` | Hiển thị lưới 8x8 (tái sử dụng 64 ô), kéo thả chuột/chạm (`IBeginDragHandler`/`IDragHandler`/`IEndDragHandler`), Ghost Preview + Highlight hàng/cột sắp nổ, khay 3 khối tự nạp mới, 2 kỹ năng Hybrid Casual bằng điểm (Xoay 90° & Đổi khay mới). | Có (uGUI trình diễn & input) |
| **Services** | `Services/OnlineLeaderboardManager.cs` | Bảng xếp hạng Online bất đồng bộ bằng `Awaitable` (Unity 6) tương thích WebGL: hỗ trợ Unity Gaming Services Leaderboards (`#if UGS_LEADERBOARDS`), REST API (`UnityWebRequest`) và Local Top 10 Fallback (`PlayerPrefs`). | **KHÔNG** |
| **UI** | `UI/FloatingTextItem.cs`, `UI/LeaderboardRowView.cs`, `UI/PuzzleHUDManager.cs` | Hiển thị điểm (cuộn số mượt), kỷ lục cá nhân (`PlayerPrefs`), nút kỹ năng, pool 8 chữ bay Combo, bảng Top 10 tái sử dụng 10 dòng, màn hình Game Over + nhập tên + gửi điểm + Chơi lại. | Có (uGUI + TextMeshPro) |
| **Editor** | `Editor/CyberBlockBlastSetupEditor.cs` | 1-click tạo 8 asset `BlockShapeData`, 1-click dựng toàn bộ Scene 8x8 Cyber Neon UI (tương thích Unity 6 Input System), và 1-click bật/tắt `UGS_LEADERBOARDS`. | Editor only |

---

## 2. Chi tiết tối ưu hiệu năng (0 GC Allocation & WebGL Safety)

1. **Zero-GC trong lúc kéo thả (`OnDrag`):**
   - `GridManager` duy trì mảng 2 chiều `CellState[8, 8]` làm nguồn dữ liệu chuẩn, đồng bộ song song với 1 biến `ulong _occupiedMask` (64 bit = 64 ô).
   - `GridManager.EvaluatePreview(...)` trả về `readonly struct PreviewResult` cấp phát trên stack với `GhostCellsMask` và `ClearLinesMask` (0 array, 0 List, 0 LINQ).
   - `DraggableBlock` cache `_lastPreviewOrigin` — chỉ gọi `EvaluatePreview` và `GridBoardView.ShowPreview` khi tâm ô `(0,0)` nhảy sang ô lưới mới.
   - `GridBoardView.ShowPreview` chỉ duyệt các hàng/ô thuộc `_activePreviewDirtyMask | newMask`, bỏ qua ngay các hàng trống bằng phép dịch bit.
   - Animation pop, clear flash, trượt trả khối về khay và chữ bay Combo đều dùng biến thời gian đơn giản cập nhật tập trung trong `Update()` (chỉ chạy khi có item đang active), **không dùng `StartCoroutine`** để tránh cấp phát `IEnumerator`.
2. **Object Pooling & Tái sử dụng hoàn toàn:**
   - 64 ô `GridCellView` trên bàn cờ 8x8 khởi tạo 1 lần duy nhất.
   - 3 slot `DraggableBlock` tái sử dụng pool sẵn 9 ô con (`Image` tắt `raycastTarget`, chỉ vùng chạm gốc nhận raycast).
   - 8 `FloatingTextItem` cho hiệu ứng chữ bay điểm & Combo.
   - 10 `LeaderboardRowView` cập nhật in-place bằng `char[]` + `TMP_Text.SetCharArray(...)` cho số điểm phân tách dấu phẩy (`1,234,560`) và `TMP_Text.SetText("#{0}", rank)` (0 cấp phát chuỗi).
3. **An toàn cho WebGL đơn luồng (Unity 6):**
   - Không dùng `System.Net.Http.HttpClient`, `Task.Run`, hay `Task.Delay`.
   - `UnityWebRequest` được `await` trên main thread bằng `Awaitable.NextFrameAsync(ct)` kết hợp `destroyCancellationToken` của Unity 6.
   - Tuân thủ đúng thứ tự khởi tạo UGS: `UnityServices.InitializeAsync()` -> `AuthenticationService.Instance.SignInAnonymouslyAsync()` -> `UpdatePlayerNameAsync()` -> `LeaderboardsService.Instance.AddPlayerScoreAsync()` / `GetScoresAsync()`.
   - Chuẩn hóa tên người chơi (loại bỏ khoảng trắng để không bị lỗi validation từ UGS `UpdatePlayerNameAsync`) và chuyển đổi `LeaderboardEntry.Rank` từ 0-based của UGS sang 1-based (`#1..#10`) trên UI.

---

## 3. Danh sách tệp đã tạo

### Scripts (`Assets/_Project/Scripts/`)
- `Core/CellState.cs`
- `Core/GridManager.cs`
- `ScriptableObjects/BlockShapeData.cs` (+ `BlockShapeData.cs.meta` cố định GUID cho 8 asset mẫu)
- `Gameplay/GridCellView.cs`
- `Gameplay/GridBoardView.cs`
- `Gameplay/DraggableBlock.cs`
- `Gameplay/TrayManager.cs`
- `Gameplay/GameController.cs`
- `Services/OnlineLeaderboardManager.cs`
- `UI/FloatingTextItem.cs`
- `UI/LeaderboardRowView.cs`
- `UI/PuzzleHUDManager.cs`
- `Editor/CyberBlockBlastSetupEditor.cs`

### 8 Asset `BlockShapeData` mẫu (`Assets/_Project/ScriptableObjects/Shapes/`)
1. `Shape_01_Single1x1.asset` — Ô đơn `1x1` (`#00F0FF` Cyber Cyan)
2. `Shape_02_BarH1x3.asset` — Thanh ngang `1x3` (`#FF2E93` Electric Magenta)
3. `Shape_03_BarV1x4.asset` — Thanh dọc `1x4` (`#39FF14` Neon Lime)
4. `Shape_04_CornerL3x2.asset` — Góc chữ L `3x2` (`#FF8A00` Solar Orange)
5. `Shape_05_Square2x2.asset` — Vuông `2x2` (`#FFE600` Laser Yellow)
6. `Shape_06_Square3x3.asset` — Khối `3x3` (`#A855F7` Hyper Violet)
7. `Shape_07_TShape3x2.asset` — Chữ T `3x2` (`#3B82F6` Plasma Blue)
8. `Shape_08_CornerSmall2x2.asset` — Góc L nhỏ `2x2` (`#FF4D6D` Cyber Coral)

### Tài liệu
- `SETUP_GUIDE.md` — Hướng dẫn dựng nhanh 1-click & thủ công + cấu hình UGS/REST WebGL.
- `AI_LOG.md` — Nhật ký thiết kế và kiểm tra dự án.

---

## 4. Ghi chú kiểm thử & Chỉnh sửa trong quá trình phát triển

- **Bắt lỗi logic `RefillTray` (Reroll Skill):** Phát hiện trường hợp `rerollRefillsAllSlots = false` cần phân biệt rõ giữa nạp đủ 3 ô (`FillAllSlots`) và chỉ đổi các ô còn khối (`RerollOccupiedOnly`); đã refactor bằng enum `TrayRefillMode` trong `TrayManager.cs`.
- **Bắt lỗi API TextMeshPro qua rà soát tĩnh:**
  - Sửa `TextAlignmentOptions.TopCenter` (không tồn tại trong `TMPro`) sang `TextAlignmentOptions.Top` trong `CyberBlockBlastSetupEditor.cs`.
  - Thay `TMP_Text.SetText("{0:N0}", ...)` (TMP `SetText` không hỗ trợ specifier `:N0` chuẩn .NET) bằng hàm `SetGroupedNumber` dùng `char[]` tái sử dụng + `TMP_Text.SetCharArray(...)` trong `PuzzleHUDManager.cs` và `LeaderboardRowView.cs` — vừa có dấu phẩy hàng nghìn cho cả kiểu `long`, vừa đạt 0 GC.
- **Tương thích trình biên dịch không cần cài sẵn UGS:** Bọc toàn bộ SDK UGS trong `#if UGS_LEADERBOARDS` và bổ sung menu Editor bật/tắt `UGS_LEADERBOARDS` giúp dự án biên dịch sạch 0 lỗi ngay khi kéo vào project Unity 6 mới.
- **Tương thích Unity 6 Input System:** `CyberBlockBlastSetupEditor.EnsureEventSystem()` tự động gắn `InputSystemUIInputModule` khi `#if ENABLE_INPUT_SYSTEM` bật, tránh lỗi `StandaloneInputModule` trên Unity 6.
- **Trạng thái biên dịch & kiểm thử thực tế trên Unity `6000.6.12f1`:**
  - Đã khởi tạo đầy đủ dự án Unity 6 2D URP tại `CyberBlockBlast8x8`, bổ sung `com.unity.modules.unitywebrequest` vào `Packages/manifest.json`, và import đồng bộ `TMP Essential Resources.unitypackage`.
  - Bắt & sửa triệt để 2 thay đổi API của Unity `6000.6`: thay `Object.GetInstanceID()` (`CS0619`) bằng `colorId` đóng gói từ RGB (`GridManager.cs`), thay `FindFirstObjectByType` (`CS0618`) bằng `FindAnyObjectByType` (`CyberBlockBlastSetupEditor.cs`), và thêm property `UgsLeaderboardId` xóa cảnh báo `CS0414`.
  - Tạo thêm sprite 9-slice bo góc `Assets/_Project/Art/CyberTile.png` và dựng tự động `Assets/_Project/Scenes/MainGame.unity` (đăng ký làm Scene #0 trong Build Settings, 27/27 nhãn `TMP_Text` có font SDF hợp lệ).
  - Kết quả biên dịch & chạy kiểm thử `VerifyCoreLogicAndScene()` trên Unity `6000.6.12f1`: **ExitCode 0 — 0 lỗi biên dịch, 0 cảnh báo, 0 ngoại lệ**; kiểm thử `EvaluatePreview` (dự đoán 2 line đồng thời), xóa đồng thời hàng + cột, thưởng `All-Clear`, và `HasAnyValidMove` (bàn cờ kiểu bàn cờ vua Deadlock) đều **PASSED**.
- **Nâng cấp giao diện Vivid Cyber Arcade Synthwave Neon:**
  - Tạo 7 sprite PNG thủ công độ nét cao trong `Assets/_Project/Resources/CyberArt/` + `Assets/_Project/Art/CyberTile.png` (gạch ngọc 3D bo góc mượt không vệt ghép, khe chìm socket, khung kính viền phát sáng, nền Synthwave Gradient có hào quang Cyan/Magenta + lưới holographic, và 3 icon `Rotate / Reroll / Trophy`).
  - Thêm `Editor/CyberArtImportPostprocessor.cs` tự cấu hình Sprite 2D/UI & viền 9-slice khi Unity import.
  - Thêm `UI/CyberThemePalette.cs` (bảng màu chuẩn + `VertexGradient` cho TMP + `ColorBlock` 4 trạng thái cho nút) và `UI/CyberNeonSkinApplier.cs` tự động áp giao diện ngay khi `PuzzleHUDManager.Awake()` chạy (và menu `Cyber Block Blast > 4. Apply Vivid Cyber Neon Theme to Open Scene`).
  - Bổ sung caro 2 tông cho bàn cờ `8x8`, nhịp nhấp nháy phát sáng cho hàng/cột sắp nổ, rung nhẹ giảm chấn bàn cờ khi ăn line/Combo (`GridBoardView.cs`), và hiệu ứng nảy điểm + nhịp phát sáng huy hiệu Combo (`PuzzleHUDManager.cs`), tất cả đạt 0 GC.
- **Nâng cấp ăn điểm hàng dọc (Vertical Columns) & Cross-Clear:**
  - Tách riêng `RowsCleared`, `ColumnsCleared`, `IsCrossClear` trong `CellState.cs` & `GridManager.cs`, bổ sung điểm cơ bản riêng cho hàng dọc (`basePointsPerColumn = 100`) và điểm thưởng ăn chéo ngang + dọc (`crossClearBonusPoints = 50`), quét trực tiếp cả 8 hàng ngang & 8 hàng dọc từ mảng `CellState[8,8]`.
  - Bổ sung sóng sáng lan truyền theo hướng (chạy từ dưới lên trên khi ăn hàng dọc, trái sang phải khi ăn hàng ngang) trong `GridCellView.cs` & `GridBoardView.cs` (0 GC).
  - Hiển thị chữ bay rõ loại ăn điểm: `COLUMN CLEAR!`, `DOUBLE COLUMN!`, `ROW CLEAR!`, `CROSS CLEAR!`, `COMBO xN COL!/CROSS!` trong `PuzzleHUDManager.cs`.
  - Thêm `UpdateResponsiveCanvasScaler()` tự khớp `matchWidthOrHeight` (`1f` trên màn rộng `16:9` / Free Aspect, `0f` trên màn dọc hẹp) giúp cả 8 hàng dọc không bao giờ bị cắt cạnh, và thêm `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]` trong `CyberNeonSkinApplier.cs` để hoạt động ổn định khi tắt Reload Domain.
- **Vòng rà soát & tinh chỉnh tỷ lệ giao diện (Pass 2 sau ảnh chụp thực tế):**
  - Sửa lỗi khối gạch bị bo tròn quá đà (do 9-slice `44px` trên ô `96px`): vẽ lại `CyberTile.png` và `CyberEmptyCell.png` dạng **khối vuông bo góc sắc nét (~10%)** không vệt ghép và chuyển ô vuông sang `Image.Type.Simple`.
  - Đồng nhất toàn bộ bố cục vào **cột trung tâm `980px`** (`TopHUD` 980x216 không còn bị kéo dẹt toàn màn hình rộng, `BoardFrame_8x8` 980x980 với ô lớn `110px`, `SkillsBar` 2 nút `474x124`, `BottomTray` 980x400 có 3 đế chìm `SlotPodBg` + khối phóng to `0.66x`).
  - Vẽ lại `CyberBackdrop.png` vuông `1024x1024` kèm `AspectRatioFitter (EnvelopeParent)` giúp lưới holographic giữ nguyên tỷ lệ vuông trên mọi màn hình `16:9`, `21:9` và `9:16`.
- **Bổ sung Màn hình Sảnh (Cyber Arcade Lobby):**
  - Tạo thêm 2 icon vector `Icon_Play.png` & `Icon_Home.png` trong `Assets/_Project/Resources/CyberArt/`.
  - Thêm `UI/LobbyScreenController.cs`: tự dựng giao diện Sảnh đồng nhất cột `980px` với cụm gạch ngọc Neon bay lơ lửng, tiêu đề Gradient `CYBER BLOCK BLAST`, thẻ hồ sơ hiển thị **Personal Best** (`PlayerPrefs`) + nhập **Pilot Name**, nút **`PLAY NOW`** phát sáng nhịp thở (fade mượt 0-GC), nút **`TOP 10`** mở bảng xếp hạng đè lên trên Sảnh, và modal **`HOW TO PLAY`** giải thích luật ăn hàng ngang/dọc, Cross-Clear và 2 kỹ năng.
  - Bổ sung nút **`HOME`** trong `TopHUD` và nút **`LOBBY`** bên cạnh `PLAY AGAIN` ở màn Game Over (`CyberNeonSkinApplier.cs`, `PuzzleHUDManager.cs`, `GameController.cs`) giúp chuyển đổi 2 chiều mượt mà giữa Sảnh và trận đấu.
- **Đợt nâng cấp toàn diện 4 hạng mục lớn (Âm thanh, VFX, Gameplay Depth & Tiếng Việt có dấu):**
  - **#1 Âm thanh Procedural Synthwave (`Audio/CyberAudioManager.cs`):** Tự tổng hợp 11 `AudioClip` PCM bằng `AudioClip.Create` có fade 5ms chống click (UI click, nhấc khối, đặt khối, thả sai, ăn hàng tăng cao độ theo nốt nhạc Combo, fanfare đa hàng/Cross/All-Clear, 3 kỹ năng, Game Over, cùng nền nhạc Synthwave vòng lặp 8s chuẩn WebGL tự mở lại khi có chạm đầu tiên) và nút Bật/Tắt tiếng lưu `PlayerPrefs` ở cả Sảnh lẫn `TopHUD`.
  - **#2 Hiệu ứng VFX 0-GC (`Gameplay/CyberBoardVfxController.cs` + `VfxShard.png`, `VfxLaserBeam.png`):** Pool cố định 96 mảnh tinh thể Neon bay theo trọng lực giữ đúng màu từng ô vừa nổ, 16 tia laser ngang/dọc quét qua hàng/cột và chớp màn hình nhẹ khi ăn Cross-Clear / Multi-Line / All-Clear.
  - **#3 Chiều sâu Gameplay:**
    - **Auto-Save & Nút `TIẾP TỤC` (`Core/GameSaveManager.cs`):** Tự lưu bàn cờ `8x8`, điểm, chuỗi Combo và 3 khối còn lại trong khay vào `PlayerPrefs` (JSON) sau mỗi lượt, khi về Sảnh hoặc khi thoát game; hiển thị nút `TIẾP TỤC (X Đ)` ngay tại Sảnh.
    - **Mở rộng 15 khối hình (`Shape_09`..`Shape_15`) & Độ khó động:** Bổ sung Domino `1x2`, Thanh `1x5`, Góc L lớn `3x3`, Chữ Z `3x2`, Chữ S `3x2`, Chữ nhật `2x3`, Chéo `2x2` (tự nạp bổ sung tại runtime không cần gán lại scene) với trọng số tăng dần độ khó theo điểm.
    - **Chuỗi Combo 3 lượt + Thanh năng lượng (`ComboGaugeFill`):** Gia hạn giữ chuỗi Combo trong 3 nước liên tiếp kèm thanh năng lượng mượt mà chuyển đỏ cảnh báo ở lượt cuối.
    - **Kỹ năng thứ 3 — `BOM 3×3` (`250 Đ`):** Tương tác chọn trực tiếp vùng `3×3` phát sáng cam-đỏ trên bàn cờ để nổ tung chướng ngại vật, tránh Deadlock phút chót (`GridManager.TryDetonateBomb3x3`, `GridBoardView`, `TrayManager`, `PuzzleHUDManager`, `GameController`).
  - **#5 Font Tiếng Việt Dynamic SDF & Việt hóa 100% (`UI/CyberVietnameseFontProvider.cs`, `UI/CyberStrings.cs`, `Resources/Fonts/CyberVN_Bold.ttf`):** Tạo `TMP_FontAsset` Dynamic SDF (`80pt`, padding `8px`, `1024x1024`, Multi-Atlas) tự động đăng ký vào `TMP_Settings.fallbackFontAssets` và áp lên toàn bộ Canvas + chữ bay + bảng Top 10 + Sảnh + Hướng dẫn chơi + trạng thái Online.
  - **Bắt & sửa lỗi tĩnh trước bàn giao:** Sửa lỗi trùng nhánh `else` trong `CyberNeonSkinApplier.EnsureGameOverLobbyButton` và đồng bộ `SaveCurrentRunSnapshot()` sau khi `TrayManager.RefillTray()` hoàn tất trong `HandleTrayStateChanged()` để không bao giờ lưu nhầm khay rỗng sau nước thứ 3.
- **Bước 4 — Tối ưu & Đóng gói Xuất bản WebGL (Localhost, Cloudflare Pages & itch.io):**
  - Thêm `Assets/_Project/link.xml` bảo vệ `SavedRunSnapshot`, `OnlineLeaderboardManager`, `LeaderboardEntryData` khỏi bị cắt bởi `ManagedStrippingLevel.High` khi biên dịch IL2CPP/Wasm.
  - Thêm `Core/WebGLRuntimeBootstrap.cs`: tự đặt `Application.targetFrameRate = -1` và `QualitySettings.vSyncCount = 0` trên bản WebGL để `requestAnimationFrame` mượt trên Chrome/Edge/Safari.
  - Tạo WebGL Template riêng `Assets/WebGLTemplates/CyberArcade/` (`index.html` + `thumbnail.png`) theo chuẩn macro Unity `6000.6`: giao diện tải Synthwave Neon toàn màn hình, giới hạn `devicePixelRatio <= 2`, bật `autoSyncPersistentDataPath = true` để Auto-Save/Kỷ lục/Top 10 lưu bền vững trong trình duyệt.
  - Thêm `Editor/CyberWebGLReleaseBuilder.cs` (Menu `Cyber Block Blast > WebGL > 1..5`): 1-click tối ưu PlayerSettings (`Brotli` cho Localhost/Cloudflare hoặc `Gzip + Decompression Fallback` cho itch.io, `ManagedStrippingLevel.High`, `Il2CppCodeGeneration.OptimizeSize`, `Wasm 2023`, `DiskSizeLTO`, `Geometric` memory growth, `ExplicitlyThrownOnly`, `DataCaching`), gọi `AssetDatabase.SaveAssets()`, đọc ngược kiểm chứng, xuất build WebGL và tự sinh `_headers` (chỉ gán `Content-Encoding` cho `*.br`/`*.gz`, không gán nhầm lên `*.loader.js`) + `vercel.json`.
  - Tạo server chạy thử `localhost` không cần Python/Node (`RunWebGL_Localhost.ps1` + `.bat`), công cụ nén ZIP chuẩn gốc cho itch.io (`Package_ItchIO_Zip.ps1` + `.bat`) và tài liệu `WEBGL_DEPLOY_GUIDE.md`.
