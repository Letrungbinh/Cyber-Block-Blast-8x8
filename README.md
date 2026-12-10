# Cyber Block Blast 8×8 — Unity 6 WebGL Hybrid-Casual Puzzle

<p align="center">
  <img src="Docs/Cover.png" alt="Cyber Block Blast 8x8 Cover" width="630" />
</p>

<p align="center">
  <a href="https://letrungbinh.itch.io/cyber-block-blast-8x8"><strong>▶ Chơi thử trực tiếp trên trình duyệt (itch.io WebGL Demo)</strong></a>
  &nbsp;•&nbsp;
  <a href="AI_LOG.md"><strong>Nhật ký kỹ thuật &amp; AI Log</strong></a>
  &nbsp;•&nbsp;
  <a href="WEBGL_DEPLOY_GUIDE.md"><strong>Hướng dẫn Build WebGL</strong></a>
</p>

---

## Tổng quan dự án

**Cyber Block Blast 8×8** là game giải đố lưới 2D phong cách **Synthwave Cyber Neon** được xây dựng trên **Unity 6 (`6000.6.12f1`, 2D URP, uGUI + TextMeshPro)** và tối ưu xuất bản **WebGL** (gói triển khai chỉ **~10.2 MB**).

Dự án tập trung vào **kiến trúc sạch tách bạch logic khỏi giao diện**, **0 GC allocation trong hot path kéo thả & VFX**, **Game Feel đầy đủ** (âm thanh Synthwave tổng hợp hoàn toàn bằng code, laser & mảnh vỡ tinh thể pooled, thanh Combo 3 lượt), và **bộ công cụ Editor 1-click** để khởi tạo dữ liệu, dựng Scene và đóng gói bản WebGL.

---

## Tính năng nổi bật

- **Lõi lưới 8×8 tách biệt hoàn toàn UI (`GridManager`):**
  - Lưu trạng thái bằng mảng `CellState[8,8]` đồng bộ song song với **64-bit bitmask (`ulong`)**.
  - Kiểm tra đặt khối (`CanPlaceShape`), xem trước Ghost Preview + tô sáng hàng/cột sắp nổ (`EvaluatePreview`), xóa đồng thời hàng ngang & cột dọc, thưởng **Cross-Clear (+50)**, **All-Clear**, và phát hiện **Deadlock (Game Over)** tức thời qua `HasAnyValidMove`.
- **Chiều sâu Hybrid-Casual:**
  - **15 khối `BlockShapeData`** (ScriptableObject data-driven, cache sẵn 4 góc xoay `0°/90°/180°/270°` 0-GC) với trọng số tăng độ khó động theo điểm số.
  - **Chuỗi Combo 3 lượt** kèm thanh năng lượng mượt (chuyển đỏ cảnh báo ở nước cuối).
  - **3 kỹ năng chiến thuật dùng điểm:** **Xoay 90°** (`100 Đ`), **Đổi khay mới** (`150 Đ`), và **Bom 3×3** (`250 Đ`) chọn trực tiếp vùng phá hủy trên bàn cờ.
  - **Auto-Save & Nút `TIẾP TỤC`:** Lưu bàn cờ `8×8`, điểm, chuỗi Combo và 3 khối trong khay qua `PlayerPrefs` JSON (hỗ trợ `autoSyncPersistentDataPath` trên WebGL).
- **Âm thanh & VFX chuẩn Game Feel (0-GC, WebGL-safe):**
  - **Procedural Synthwave Audio (`CyberAudioManager`):** Tự tổng hợp 11 `AudioClip` PCM có fade 5ms chống click (nhấc/đặt khối, Combo tăng cao độ theo nốt nhạc, fanfare đa hàng, 3 kỹ năng, Game Over, nhạc nền vòng lặp 8s) + nút Bật/Tắt tiếng đồng bộ ở Sảnh và HUD.
  - **Zero-GC Pooled VFX (`CyberBoardVfxController`):** 96 mảnh tinh thể Neon văng theo trọng lực đúng màu từng ô nổ, 16 tia laser quét hàng/cột và chớp màn hình nhẹ ở các mốc lớn.
- **Việt hóa 100% & Sảnh Arcade (`LobbyScreenController`):**
  - Dynamic SDF Font tiếng Việt ([CyberVietnameseFontProvider.cs](Assets/_Project/Scripts/UI/CyberVietnameseFontProvider.cs)) hỗ trợ đầy đủ dấu tiếng Việt trên Editor và WebGL.
  - Sảnh chơi có Hồ sơ kỷ lục cá nhân, đổi tên người chơi, nút `TIẾP TỤC`, modal `HƯỚNG DẪN` và bảng **Top 10** (sẵn sàng chuyển sang REST API hoặc Unity Gaming Services Leaderboards bằng `Awaitable` đơn luồng cho WebGL).

---

## Kiến trúc mã nguồn (`Assets/_Project/Scripts/`)

| Tầng | Thành phần chính | Trách nhiệm | Phụ thuộc UI? |
|---|---|---|---|
| **Core** | `CellState.cs`, `GridManager.cs`, `GameSaveManager.cs`, `WebGLRuntimeBootstrap.cs` | Logic bàn cờ `8×8` + bitmask 64-bit, Combo 3 lượt, Bom `3×3`, Deadlock, Auto-Save JSON, frame pacing WebGL | **Không** |
| **Data** | `ScriptableObjects/BlockShapeData.cs` + 15 `.asset` | Tọa độ tương đối, màu Neon, trọng số spawn, precompute 4 góc xoay 0-GC | **Không** |
| **Audio** | `Audio/CyberAudioManager.cs` | Tổng hợp 11 SFX & BGM Synthwave PCM 100% bằng code, Mute lưu `PlayerPrefs` | **Không** |
| **Gameplay** | `GridCellView.cs`, `GridBoardView.cs`, `DraggableBlock.cs`, `TrayManager.cs`, `CyberBoardVfxController.cs`, `GameController.cs` | Kéo thả 0-GC, Ghost Preview, ngắm Bom `3×3`, pool VFX 96 mảnh + 16 tia laser, điều phối sự kiện | Có (uGUI) |
| **Services** | `Services/OnlineLeaderboardManager.cs` | Bảng xếp hạng bất đồng bộ `Awaitable` (UGS / REST `UnityWebRequest` / Local Top 10) | **Không** |
| **UI** | `CyberStrings.cs`, `CyberThemePalette.cs`, `CyberVietnameseFontProvider.cs`, `CyberNeonSkinApplier.cs`, `LobbyScreenController.cs`, `PuzzleHUDManager.cs`, `FloatingTextItem.cs`, `LeaderboardRowView.cs` | Giao diện cột trung tâm `980px` responsive, font SDF tiếng Việt, Sảnh, HUD, pool chữ bay Combo & Top 10 | Có (uGUI + TMP) |
| **Editor** | `CyberArtImportPostprocessor.cs`, `CyberBlockBlastSetupEditor.cs`, `CyberWebGLReleaseBuilder.cs` | Tự động import Sprite/Font, 1-click dựng Scene & test logic, 1-click tối ưu + build WebGL + đóng gói `.zip` | Editor only |

---

## Cách mở & chạy dự án

1. Mở dự án bằng **Unity 6 (`6000.6.12f1`)** qua Unity Hub.
2. Mở Scene **`Assets/_Project/Scenes/MainGame.unity`** và nhấn **▶ Play**.
3. Để xuất bản **WebGL** (kèm tối ưu nén & tự đóng gói `.zip`):
   - Menu **`Cyber Block Blast` → `WebGL` → `3. Build WebGL + ZIP (Localhost & Cloudflare)`** (chạy thử bằng `RunWebGL_Localhost.bat`).
   - Hoặc **`4. Build WebGL + ZIP (itch.io Ready)`** để lấy file `.zip` đăng thẳng lên itch.io.

Xem thêm chi tiết quá trình thiết kế, sửa lỗi thực tế và cách phối hợp với AI coding tools tại **[AI_LOG.md](AI_LOG.md)**.
