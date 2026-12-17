# 輸入法小幫手 IME Helper

專門解決 Windows 輸入法的各種疑難：注音一直跑出來、打不出中文、注音打出簡體字、切換鍵亂掉、全形半形卡住……點幾下就好，改壞了也能一鍵復原。

## ⬇ 下載

**[下載 IME-Helper.cmd](https://github.com/AIXAI-tools/AIXAI-IME-helper/releases/latest/download/IME-Helper.cmd)**

只有一個檔案，點兩下就會打開，不用安裝，也不需要系統管理員權限。支援 Windows 10、Windows 11。

> 從網路下載 `.cmd` 檔時，瀏覽器或 Windows 可能會跳出警告，這是一般的保護提醒：
> - **瀏覽器說「可能有害」**：按「保留」（Edge 要先按「…」再選「保留」）。
> - **Windows 說「Windows 已保護您的電腦」**：按「其他資訊」→「仍要執行」。

![輸入法清單](assets/screens/tab1.png)

## 能解決什麼

滑鼠移到任何文字或按鈕上，都會出現更詳細的說明。

| 分頁 | 解決的問題 |
|---|---|
| 輸入法清單 | 注音一直跑出來、切換清單太多：勾選要留哪些輸入法（嘸蝦米、注音、倉頡、速成、大易、行列…），選一個當預設；若電腦原本有簡體中文（中國）語言，也能一併移除 |
| 修復 | 打不出中文、輸入法卡住、選字窗不見：重新啟動輸入法服務，不用重開機。也能把設定套用到登入畫面，或產生「輸入法狀況報告」 |
| 微軟注音 | 一開始是英文、打出簡體字、不小心切到全形 |
| 切換方式 | 切換語言／輸入法的快捷鍵（Alt+Shift、Ctrl+Shift、不使用）；每個程式各自記住輸入法 |
| 還原 | 回到第一次使用前的樣子，或恢復 Windows 原廠設定 |

<details>
<summary>其他畫面</summary>

![修復](assets/screens/tab2.png)
![微軟注音](assets/screens/tab3.png)
![切換方式](assets/screens/tab4.png)
![還原](assets/screens/tab5.png)
![回報問題](assets/screens/feedback.png)

</details>

## 安全嗎？

- 只改**目前登入的這個帳號**的輸入法設定；英文、日文等其他語言不會動，簡體中文只有主動勾選移除時才會動。
- 第一次修改前會**自動備份**，隨時可以到「還原」分頁改回來。
- 「套用到登入畫面」是唯一需要系統管理員權限的功能，會先跳出確認視窗。
- 程式是公開的 PowerShell 原始碼（`src/` 資料夾），可以用記事本打開 `IME-Helper.cmd` 檢查。

## 回報問題、更新

- 左下角「回報問題」可以直接寄給開發者，也可以到 [Issues](https://github.com/AIXAI-tools/AIXAI-IME-helper/issues) 留言。會送出哪些資料請看 [隱私說明](PRIVACY.md)。
- 有新版時，小幫手底部會出現「↑ 有新版」，按一下就會自動下載、核對檔案指紋（SHA256），確認是官方版本後更新。

## 開發

```
powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1        # 把 src/ 組成 dist/IME-Helper.cmd
powershell -NoProfile -ExecutionPolicy Bypass -File tests\unit.ps1   # 邏輯測試（不會改到真的設定）
```

原始碼依功能拆成 `src/` 底下的模組（輸入法清單、微軟注音與快捷鍵、修復、備份還原、狀況報告、連網、畫面），`build.ps1` 依序接成單一檔案發布。

## 授權

[MIT](LICENSE)。嘸蝦米是行易有限公司的註冊商標，本工具與其無關，只是幫你整理 Windows 的輸入法設定。
