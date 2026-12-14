# Capri VN và Game Mode

Bản thử dành cho Windows x64, phát triển từ [Capri Desktop của Lachy](https://github.com/lachydotmcg/capri-desktop), commit `f809caf`. Xem [giấy phép PolyForm Noncommercial](../LICENSE.md) và [thông báo của các tác giả](../THIRD-PARTY-NOTICES.md).

## CapriVN.exe

Ứng dụng Capri Desktop có nhận dạng tiếng Việt cục bộ qua mic. Bản này dùng thư mục riêng `%LOCALAPPDATA%\Capri-VN-Preview`, tên đồng bộ riêng và tắt cài đặt, tự cập nhật, khởi động cùng Windows cùng chức năng gỡ bản hệ thống. Không nhập tài khoản, lịch sử hay mod của bản chính. Bản dựng độc lập bỏ qua việc đóng gói driver camera, cáp âm thanh và Discord Companion.

1. Mở **CapriVN.exe**. Đây là hồ sơ mới. Thiết lập dịch vụ trò chuyện và giọng đọc trong ứng dụng nếu cần. Các dịch vụ trực tuyến có thể phát sinh phí.
2. Nhấp phải biểu tượng Capri VN trong khay hệ thống, chọn **Capri VN · Micro tiếng Việt**. Chọn **Thử micro tại chỗ…**, chọn mic, bấm bắt đầu, nói một câu rồi bấm kết thúc. Nút **Dùng mic này** lưu thiết bị. Cửa sổ thử không gửi lời nói và không lưu âm thanh.
3. Bật **Nghe tiếng Việt khi trò chuyện** và dùng **Bật / tắt trò chuyện** hoặc Voice Chat. Chế độ tiếng Việt dùng trực tiếp lời bạn nói, không yêu cầu từ đánh thức. Đổi mic bằng menu hoặc phần Voice. Chọn Windows Speech thủ công sẽ ghi đè nhận dạng cục bộ.
4. Khi trò chuyện, văn bản có thể được gửi tới dịch vụ AI và lưu theo cấu hình Capri. Mô hình nhận dạng âm thanh chạy bằng CPU. Không có xác thực danh tính người nói. Chọn đúng thiết bị nếu nhiều người cùng ở trong phòng.

### Phản hồi nhanh khi nói

Trong menu **Capri VN · Micro tiếng Việt**, bật hoặc tắt **Phản hồi nhanh khi nói**. Tùy chọn mặc định bật, kể cả khi nâng cấp từ bản thử đầu tiên. Mở **Thời gian xử lý gần nhất…** để xem riêng thời gian nhận dạng lời nói, xử lý câu hỏi và tạo giọng đọc. Các số này nằm trong bộ nhớ của ứng dụng. Dấu gạch ngang biểu thị chưa có số đo.

- Với Voice Chat tiếng Việt, ứng dụng chờ 5 khối âm thanh im lặng thay vì 9 khối. Mỗi khối dài 100 ms. Khi âm thanh chưa sẵn sàng, ứng dụng bắt đầu hiện lời đáp sau khoảng 300 ms kể từ khi có văn bản. Tốc độ tạo âm thanh còn tùy dịch vụ giọng nói.
- Với câu trò chuyện thông thường qua gói ChatGPT, nếu đang chọn `default` hoặc `gpt-6-luna`, ứng dụng dùng `gpt-6-luna` với `model_reasoning_effort=low`. Lượt này dùng `codex exec --ignore-user-config` để tránh nạp cấu hình công cụ, giữ phiên đăng nhập ChatGPT, chế độ tạm thời và sandbox chỉ đọc. Không sửa `config.toml` của Codex.
- Đầu vào văn bản, thông tin hình ảnh, cuộc gọi và các bước thực thi công cụ giữ cách xử lý riêng. Nếu Codex không hỗ trợ tùy chọn này, tài khoản không có Luna, muốn trả lời sâu hơn hoặc thường ngừng giữa câu, hãy tắt chế độ nhanh.

Kiểm tra ngoại tuyến bằng bản dựng thử độc lập, đặt chương trình thử cạnh CapriVN.exe trong thư mục dựng. Chương trình thay Codex bằng bộ mô phỏng và xác nhận chế độ của ba lượt trò chuyện.

```powershell
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /platform:x64 /codepage:65001 /r:System.Windows.Forms.dll /out:out\preview\Check-VietnameseVoice.exe ci\Check-VietnameseVoice.cs
.\out\preview\Check-VietnameseVoice.exe .\out\preview\CapriVN.exe
```

## CapriGame.exe

Mở riêng hoặc từ khay hệ thống của Capri VN. Bản này không dùng mic. Microsoft Edge WebView2 Runtime cần có sẵn. Bấm **Bắt đầu tự chơi** để chạy Riftward. **Esc** hoặc **Dừng bot** trả điều khiển. Nút **Hỏi GPT-6-Luna** chỉ hỏi ý kiến khi người dùng chủ động gửi nội dung xem trước qua khóa OpenAI API riêng và có quyền dùng model. Không tự đọc phiên ChatGPT. Kết quả tư vấn không được thực thi.

- Với game tương thích Riftward, bộ điều khiển đọc trạng thái sau mỗi bước, dự đoán quỹ đạo, tìm hướng thoát ở mép sân, hồi máu và đánh. Hồ sơ theo SHA-256 của HTML lưu tốc độ quan sát, tầm đánh, số đợt và mức thận trọng điều chỉnh theo lượng HP đã mất. `GameProfile` nằm bên cạnh chương trình.
- Với trò chơi Canvas không có API, thử **Mở game HTML khác…** và chọn `games/Signal.html`. Bấm **Học cách bạn chơi**, giữ phím mũi tên theo tín hiệu và thả khi thấy vòng tròn. Sau vài lượt chọn **Xong / Lưu mẫu**, rồi **Bắt đầu tự chơi**. Bot so khớp hình ảnh với tối đa 800 mẫu màu 20 × 12 và thao tác. Mẫu được lưu cục bộ theo nguồn của từng game. **Quên chiến thuật đã học** đặt lại hồ sơ. Các phím hỗ trợ gồm WASD, mũi tên, Space, J, E cùng chuyển động và nút trái chuột trong canvas.
- Chỉ mở HTML tin cậy, tự chứa, tối đa 32 MB. Không có máy chủ điều khiển hay quyền điều khiển toàn bộ Windows. Game yêu cầu tài nguyên ngoài, game native, đầu vào chỉ nhận sự kiện thật hoặc tình huống chưa có mẫu có thể không chạy. Chế độ học hình ảnh không tự suy ra mọi luật chơi.

### Các trường bắt buộc cho bộ điều khiển đấu trường

Đặt `window.gameAPI` trước khi trang tải xong, gồm `startGame()`, `getState()` và `sendAction(packet)` trả true khi nhận lệnh. `setAutoPlay(false)` cần có nếu game có bot riêng đang bật. Trạng thái phải có cấu trúc và đơn vị tương thích Riftward. Trục tọa độ x/z, thời gian giây, khoảng cách theo đơn vị trong thế giới.

| Nhóm | Dữ liệu |
|---|---|
| Trận | status, paused, time, wave, arenaRadius, kills, score, damageDealt, wavesCleared, result, ai.enabled |
| player | x, z, hp, maxHp, radius, stamina, dodgeCost, dodgeCooldown, attackCooldown, skillCooldown, skillRadius, dashing, invulnerable |
| enemies | id, type, x, z, distance, hp, radius, isCharging, chargeRemaining, attackRadius, recovery, stun |
| items | type, distance, x, z |
| projectiles | id, x, z, vx, vz, radius |
| Lệnh | moveX, moveZ, lookAtX, lookAtZ, attack, dodge, skill |

## Dựng từ mã nguồn

Tại thư mục gốc của fork, dùng PowerShell, Python 3 và .NET Framework 4.8 trên Windows x64. Cấp đường dẫn tới HTML Riftward mà bạn có quyền dùng. Hai thư viện x64 từ gói giọng nói của Capri được đọc và so khớp SHA-256. Có thể dùng `--runtime` trỏ tới thư mục thư viện riêng. Không đưa khóa, tệp ghi âm hoặc runtime vào Git.

```powershell
python game-mode/prepare.py --out out/preview --cache out/cache --game C:\Games\Riftward.html
$global:LASTEXITCODE = 0
./ci/build-windows.ps1 -CapriVN -OutputDirectory (Resolve-Path out/preview).Path
./ci/build-windows.ps1 -GameLab -OutputDirectory (Resolve-Path out/preview).Path
```

## Kiểm thử

```powershell
node game-mode/tests/pilot.cjs
# Bài thử Canvas cần playwright-core và Chrome
node game-mode/tests/visual.cjs
./out/preview/CapriVN.exe --test-speech | Out-Null
./out/preview/CapriVN.exe --test-companion | Out-Null
./out/preview/CapriGame.exe --bench-game | Out-Null
```

- `speech-check.json` kiểm tra âm thanh mẫu đi qua Ears và Hearing, có chữ tiếng Việt kèm dấu. Kiểm tra này không chấm độ đúng từng từ. `companion-check.txt` kiểm tra Voice Chat qua lớp Companion ở chế độ thiết bị giả. Dùng `CapriVN.exe --mic-test` để mở hộp thử riêng, chỉ thu khi bấm nút.
- `GameProfile/benchmark.json` ghi nhận từ lúc controller nhìn thấy một ưu tiên nguy hiểm mới đến khi trạng thái game xác nhận di chuyển theo hướng lệnh, hồi chiêu lướt kèm bất tử hoặc hồi chiêu kỹ năng. `upper` tính từ lần quan sát liền trước. `nextStepMs` là khoảng đến bước mô phỏng tiếp theo trên toàn trận. Phép đo không gồm độ trễ vật lý của màn hình, mạng, mô hình ngôn ngữ hay nhận dạng giọng nói.
- Bài thử thắng khi qua đủ trận, không dùng bot game, không lỗi lúc chạy controller, không có sự kiện chưa xác nhận, có Boss, ít nhất năm nguy cơ, mọi nguy cơ được xác nhận dưới 150 ms và P95 các bước dưới 150 ms. Kiểm tra cả `nextStepMs.max` để thấy các khung hình chậm bất thường.

## Ghi công

Bản dùng cá nhân, phi thương mại. [Zipformer-30M-RNNT-6000h của hynt](https://huggingface.co/hynt/Zipformer-30M-RNNT-6000h) theo [CC BY-NC-ND 4.0](https://creativecommons.org/licenses/by-nc-nd/4.0/). Trọng số int8 giữ nguyên từ [sherpa-onnx](https://github.com/k2-fsa/sherpa-onnx/releases/tag/asr-models). Tệp WAV kiểm tra từ [nguyenvulebinh](https://huggingface.co/nguyenvulebinh/wav2vec2-base-vietnamese-250h/tree/main/audio-test). Thư viện nhận dạng dùng sherpa-onnx và ONNX Runtime. WebView2 có giấy phép riêng đi kèm NuGet.
