# Hướng dẫn Tối ưu & Xuất bản WebGL — Cyber Block Blast 8×8 (Unity 6)

Dự án đã được cấu hình sẵn theo tiêu chuẩn tối ưu Unity 6 WebGL (`optimize-web`):
- **Nén Brotli / Gzip** + `Il2CppCodeGeneration.OptimizeSize` + `ManagedStrippingLevel.High` + `Strip Engine Code` + `Wasm 2023` + `DiskSizeLTO`.
- **`link.xml`** bảo vệ lớp JSON (`SavedRunSnapshot`, `OnlineLeaderboardManager`) không bị cắt mất khi Stripping mức High.
- **`WebGLRuntimeBootstrap.cs`** tự đặt `Application.targetFrameRate = -1` & `vSyncCount = 0` trên WebGL để trình duyệt (Chrome/Edge/Safari) tự đồng bộ `requestAnimationFrame` mượt mà.
- **Template `CyberArcade`** toàn màn hình Synthwave Neon, giới hạn `devicePixelRatio <= 2`, bật `autoSyncPersistentDataPath = true` giúp **Auto-Save (`TIẾP TỤC`)**, **Kỷ lục**, **Top 10 nội bộ** và **Âm thanh** lưu bền vững trong trình duyệt.

---

## Bước 1: Xuất bản WebGL trong Unity 6 (1 cú click)

Trong cửa sổ **Unity 6 Editor**, mở thanh menu trên cùng:
- **Để chạy thử `localhost` hoặc đăng Cloudflare Pages / Netlify / Vercel (nhẹ nhất — nén Brotli):**
  Chọn **`Cyber Block Blast` → `WebGL` → `3. Build WebGL Release -> Builds/WebGL (Localhost & Cloudflare)`**
- **Để đăng lên `itch.io` (tương thích 100% — nén Gzip + Decompression Fallback):**
  Chọn **`Cyber Block Blast` → `WebGL` → `4. Build WebGL Release -> Builds/WebGL_ItchIO (itch.io Ready)`**

*(Lần build WebGL đầu tiên sẽ mất khoảng 2–5 phút để IL2CPP biên dịch WebAssembly; các lần sau nhanh hơn nhiều.)*

---

## Bước 2: Chạy thử ngay trên trình duyệt máy tính (`localhost`)

> Không mở trực tiếp `index.html` bằng `file://` vì trình duyệt chặn WebAssembly và Brotli.

1. Mở thư mục dự án `CyberBlockBlast8x8`.
2. Nháy đúp vào **`RunWebGL_Localhost.bat`** (không cần cài Python hay Node.js).
3. Trình duyệt sẽ tự mở **`http://localhost:8080/`** với đầy đủ header `Content-Encoding: br` và `Content-Type: application/wasm`.
4. **Kiểm tra nhanh trong DevTools (`F12` → Network & Console):**
   - Console không có lỗi đỏ.
   - Các file `Build/*.wasm.br`, `Build/*.js.br`, `Build/*.data.br` trả về header `Content-Encoding: br` và `Build/*.wasm.br` có `Content-Type: application/wasm`.

---

## Bước 3A: Đăng miễn phí lên Cloudflare Pages (HTTPS toàn cầu)

Bản build tại `Builds/WebGL` đã được tự động tạo sẵn file **`_headers`** đúng chuẩn cho Brotli (không áp nhầm lên `*.loader.js`):
1. Truy cập Cloudflare Dashboard → **Workers & Pages** → **Create** → **Pages** → **Direct Upload**.
2. Kéo thả toàn bộ thư mục **`Builds/WebGL`** (gồm `index.html`, `Build/`, `_headers`) và nhấn **Deploy**.
3. Nhận ngay đường link `https://<ten-du-an>.pages.dev` chơi mượt trên cả máy tính lẫn điện thoại!

*(Nếu dùng **Vercel**, file `Builds/WebGL/vercel.json` cũng đã được tự động tạo sẵn.)*

---

## Bước 3B: Đăng lên itch.io

1. Chạy menu **`Cyber Block Blast` → `WebGL` → `4. Build WebGL Release -> Builds/WebGL_ItchIO (itch.io Ready)`**.
2. Nháy đúp **`Package_ItchIO_Zip.bat`** để đóng gói tự động **`Builds/CyberBlockBlast8x8_ItchIO.zip`** (`index.html` nằm ngay gốc file ZIP).
3. Trên trang tạo project **itch.io**:
   - Chọn **Kind of project:** `HTML`.
   - Upload `CyberBlockBlast8x8_ItchIO.zip` và tích chọn **"This file will be played in the browser"**.
   - **Viewport dimensions:** gợi ý `1280 × 720` hoặc bật **"Mobile friendly"** + **"Fullscreen button"**.

---

## Lưu ý cho CI / Đồng đội
- Thiết lập **`UnityEditor.WebGL.UserBuildSettings.codeOptimization = DiskSizeLTO`** được Unity lưu cục bộ trong `Library/EditorUserBuildSettings.asset` (thường bị `.gitignore`), vì vậy nếu sau này build trên máy khác hoặc CI, chỉ cần chạy lại menu **`Cyber Block Blast > WebGL > 1. Optimize Settings`** trước khi build.
