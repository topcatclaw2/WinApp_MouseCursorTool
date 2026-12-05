# 滑鼠十字線

Windows 系統匣小工具，會在游標所在螢幕畫出一條水平線與一條垂直線。

## 使用方式

- 啟動 `CursorCrosshair.exe` 後，程式會常駐在工作列通知區。
- 點右下角圖示右鍵，選擇「顯示十字線」來開啟或關閉。
- 選擇「開始／恢復塗鴉」或按 `Ctrl+Shift+P` 可開始塗鴉。按住滑鼠左鍵即可自由畫線、圈選，拖曳到另一個螢幕也能繼續同一筆。
- 塗鴉時按 `Esc`，選「是」可清除所有筆畫；選「否」會保留筆畫並繼續塗鴉。
- 再按 `Ctrl+Shift+P` 可暫停塗鴉，保留已畫筆畫並恢復正常的單擊、雙擊與拖曳。
- 按 `Ctrl+Shift+S` 或選擇「擷取畫面…」，會立即擷取所有螢幕與目前筆畫，再讓你指定 PNG 儲存位置。暫停時也能擷取。
- 選擇「設定十字線顏色…」可使用 Windows 色彩選擇器更換顏色。
- 雙擊系統匣圖示也可以切換十字線。
- 選擇「結束」可關閉程式。

十字線預設為亮綠色，設定會保存於 `%LOCALAPPDATA%\CursorCrosshair\settings.json`。
程式圖示採用深藍底的亮綠十字線與無線滑鼠圖案。

## 建置

需要 .NET 8 SDK 與 Windows 桌面開發元件。在此資料夾執行：

```powershell
dotnet build -c Release
```

輸出程式位於 `bin\Release\net8.0-windows\CursorCrosshair.exe`。

若要發佈成單一自含執行檔，可執行：

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```
