<div align="center">

# 輸入法小幫手

**Windows 輸入法出問題？點幾下就修好，改壞了也能一鍵復原。**

### [⬇ 點這裡下載 IME-Helper.exe](https://github.com/AIXAI-tools/AIXAI-IME-helper/releases/latest/download/IME-Helper.exe)

免安裝・點兩下就開・Windows 10／11

<img src="assets/screens/tab1.png" width="420" alt="輸入法小幫手畫面">

</div>

## 能解決什麼

- **注音一直跑出來、切換清單太多** → 勾選只留你要的輸入法（嘸蝦米、注音、倉頡…），順便選預設
- **打不出中文、選字窗不見** → 一鍵重新啟動輸入法，不用重開機
- **注音打出簡體字、一開始是英文、字變全形** → 一個勾選就改回來
- **切換鍵亂掉** → 重新設定 Alt+Shift／Ctrl+Shift
- **改壞了** → 一鍵回到第一次使用前的樣子

滑鼠移到任何按鈕上，都會出現詳細說明。

<details>
<summary><b>打開時跳出「Windows 已保護您的電腦」？</b></summary>

這是因為程式沒有付費的商業簽章，不是病毒。按「**其他資訊**」→「**仍要執行**」就好。
瀏覽器說「可能有害」時按「保留」（Edge 要先按「…」再選「保留」）。

</details>

<details>
<summary><b>安全嗎？</b></summary>

- 只改目前登入帳號的輸入法設定，英文、日文等其他語言不會動。
- 第一次修改前會自動備份，隨時可以到「還原」分頁改回來。
- 只有「套用到登入畫面」需要系統管理員權限，會先問過你。
- 原始碼全部公開（`src-cs/`）。會送出哪些資料請看 [隱私說明](PRIVACY.md)。

</details>

<details>
<summary><b>回報問題、更新</b></summary>

- 小幫手左下角「回報問題」可以直接寄給開發者，也可以到 [Issues](https://github.com/AIXAI-tools/AIXAI-IME-helper/issues) 留言。
- 有新版時底部會出現「↑ 有新版」，按一下就會自動下載、核對檔案指紋後更新。
- 還在用舊版 `IME-Helper.cmd` 的人，同樣按「↑ 有新版」就會自動換成 `IME-Helper.exe`。

</details>

<details>
<summary><b>所有畫面</b></summary>

![輸入法清單](assets/screens/tab1.png)
![修復](assets/screens/tab2.png)
![微軟注音](assets/screens/tab3.png)
![切換方式](assets/screens/tab4.png)
![還原](assets/screens/tab5.png)
![回報問題](assets/screens/feedback.png)

</details>

<details>
<summary><b>開發者</b></summary>

```
powershell -NoProfile -ExecutionPolicy Bypass -File build-exe.ps1          # 用 Windows 內建 csc 把 src-cs/ 編成 dist/IME-Helper.exe
powershell -NoProfile -ExecutionPolicy Bypass -File tests-cs\build-test.ps1  # 邏輯測試（不會改到真的設定）
```

v1.1.0 起是 C# 執行檔（`src-cs/`：畫面 `Ui*.cs`、後端 `Backend*.cs`），不需要安裝任何套件。`src/` 是 v1.0.x 的 PowerShell 版，保留作對照；`src/transition/` 是讓舊版自動換成 exe 的過渡檔（`build-transition.ps1`）。

</details>

---

[MIT](LICENSE) 授權。嘸蝦米是行易有限公司的註冊商標，本工具與其無關。
