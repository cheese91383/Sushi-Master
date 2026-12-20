# 🍣 Sushi Master

![Sushi Master 標題畫面](docs/screenshots/01_title.jpg)

一款用 Unity 製作的第一人稱壽司店經營遊戲。玩家扮演壽司師傅，站在 ㄇ 字型吧台裡，在營業時間內幫客人切魚、捏壽司、倒茶並出餐，賺到足夠的營業額就能過關。

遊戲同時支援 **電腦版（鍵盤滑鼠 / PS4 手把）** 和 **Google Cardboard VR 版（Android 手機 + 藍牙手把）**，兩者共用同一個專案。

---

## 遊戲玩法

1. **標題畫面 → 開場動畫**：鏡頭飛進店裡，選擇要挑戰的天數（DAY 1 / 2 / 3）。
2. **營業開始**：客人排隊入座，頭上會顯示點單（壽司口味，可能加點一杯茶）。
3. **切魚**：走到左邊的砧板，沿著線把魚切成片，切好的魚片會放到魚盤上。
4. **捏壽司**：拿一份醋飯放到工作台，再把配料疊上去，可以加芥末、醬油。
5. **倒茶**：拿起茶壺對準空茶杯，按「使用」倒茶。
6. **出餐**：把壽司（和茶）放到出餐區，會自動送給客人。
7. **結算**：時間到或客人都離開後顯示結算卡，依營業額給 1～3 顆星，拿到 1 顆星以上就過關並解鎖下一天。

壽司口味：鮭魚、鮪魚、花枝、玉子燒、鰻魚、甜蝦（甜蝦不用切，直接從魚盤拿）。

第一天會有情境式按鍵教學：第一次需要某個動作時，畫面會浮出對應按鍵的提示，按下去就消失；地上的箭頭和金色 ▼ 標記會指出下一步要去哪裡。

---

## 遊戲截圖

<table>
  <tr>
    <td width="50%"><img src="docs/screenshots/02_day_select.jpg" alt="選擇天數"><br><sub>選擇天數：DAY 1～3，過關才會解鎖下一天</sub></td>
    <td width="50%"><img src="docs/screenshots/03_customers_orders.jpg" alt="客人與點單"><br><sub>客人入座，頭上顯示點單</sub></td>
  </tr>
  <tr>
    <td><img src="docs/screenshots/04_fish_cutting.jpg" alt="切魚"><br><sub>切魚小遊戲：對準黃色切割線下刀</sub></td>
    <td><img src="docs/screenshots/05_tea.jpg" alt="倒茶"><br><sub>拿茶壺倒茶，倒好的茶會冒熱氣</sub></td>
  </tr>
  <tr>
    <td><img src="docs/screenshots/06_tutorial_prompt.jpg" alt="按鍵教學提示"><br><sub>按鍵教學：第一次需要時才出現，按下就消失</sub></td>
    <td><img src="docs/screenshots/07_next_step_guide.jpg" alt="下一步指引"><br><sub>下一步指引：金色 ▼ 標記與地上箭頭</sub></td>
  </tr>
  <tr>
    <td><img src="docs/screenshots/08_result_pass.jpg" alt="結算卡"><br><sub>結算卡：依營業額給星星，1 星過關</sub></td>
    <td><img src="docs/screenshots/09_pause_menu.jpg" alt="暫停選單"><br><sub>暫停選單（電腦版側欄）</sub></td>
  </tr>
  <tr>
    <td><img src="docs/screenshots/10_vr_menu.jpg" alt="VR 選單"><br><sub>VR 版暫停選單：弧形卡片（設計預覽圖）</sub></td>
    <td></td>
  </tr>
</table>

---

## 操作方式

| 動作 | 鍵盤滑鼠 | PS4 手把 |
| --- | --- | --- |
| 移動 | W A S D | 左搖桿 |
| 看 / 轉身 | 滑鼠 | 右搖桿（VR 版：轉頭 + 右搖桿每次轉 30°） |
| 拿取 / 放下 | 滑鼠左鍵 / F | ✕ |
| 使用（倒茶、加調味、直接出餐） | 滑鼠右鍵 / R | □ |
| 切魚：移動刀子 | J / L | 方向鍵左右 |
| 切魚：下刀 | K | R2 |
| 暫停選單 | Esc | OPTIONS |
| VR 視角歸正 | — | R3（按下右搖桿） |

暫停選單裡可以開關準心提示文字、下一步箭頭、按鍵教學，也可以重看教學或回到選天數選單。

---

## 開發環境

- **Unity 6000.6.2f1**（Unity 6）
- Universal Render Pipeline (URP) 17
- Input System 1.20
- TextMesh Pro
- [Google Cardboard XR Plugin](https://github.com/googlevr/cardboard-xr-plugin)（從 git 網址安裝，已寫在 `Packages/manifest.json`）

## 開啟專案

1. `git clone https://github.com/cheese91383/Sushi-Master.git`
2. 用 Unity Hub 加入專案資料夾，以 **Unity 6000.6.2f1** 開啟（第一次開啟會自動下載套件，需要網路）。
3. 打開 `Assets/Scenes/SampleScene.unity`，按 Play。

## 建置

專案在 `Assets/Settings/Build Profiles/` 裡準備了兩個 Build Profile：

### 電腦版（Windows）
選 **Windows** Build Profile 直接 Build。電腦版不會啟用 VR，畫面與操作維持一般第一人稱。

### VR 版（Android + Google Cardboard）
1. 切換到 **Android** Build Profile。
2. 上方選單執行 **Sushi Master → VR → 套用 Cardboard 的 Android 設定**（設定 Android 的 Player Settings、Gradle 範本、手機效能用的畫質）。
3. 執行 **Sushi Master → VR → 只在 Android 啟用 Cardboard**（確保電腦版不會載入 Cardboard）。
4. 手機開啟 USB 偵錯後接上電腦，Build And Run。
5. 把手機放進 Cardboard 眼鏡，用藍牙連 PS4 手把遊玩。

VR 模式是根據「有沒有啟動 XR 裝置」自動切換的：遊戲內所有畫面 UI 會自動轉成 3D 空間中的面板，並加上視線準心；電腦版完全不受影響。

---

## 專案結構

```
docs/screenshots/       README 用的遊戲截圖
Assets/
├── Scenes/
│   ├── SampleScene.unity          主場景（正式遊戲）
│   ├── SampleScene _Opening.unity 開場動畫場景
│   └── Test_*.unity / FishTea_Test.unity  各系統的測試場景
├── Scripts/
│   ├── Interaction/   互動層：拿取、放置、組合壽司、倒茶、出餐（PlayerInteractor、Grabbable、SnapSlot、ServeCounter…）
│   ├── Player/        玩家移動與鏡頭（ChefControls、CameraRig、IntroFlyIn、OpeningSequence）
│   ├── Systems/       遊戲系統：關卡流程、客人、點單、計分（GameManager、CustomerManager、OrderManager、ScoreManager）
│   ├── UI/            HUD、選天數選單、結算卡、暫停選單、教學提示、下一步指引
│   ├── VR/            Cardboard VR 模式（頭部追蹤、視線準心、世界空間 UI）
│   └── Testing/       測試用腳本
├── FishTea/Scripts/   切魚小遊戲（FishCuttingController、FishCuttingUI）
├── Prefabs/           食材、茶杯等互動道具與 UI 預製物
├── Ingredients/       壽司食材模型
├── restaurant_model/  餐廳場景模型
├── Customer/          客人角色模型
├── Resources/         執行時載入的 UI 圖片與音效
└── Fonts/             Noto Sans TC 等字型
```

### 系統之間怎麼串起來

- 做好的料理實作 `IServable`，放到出餐區後由 `ServeCounter` 產生 `ServeResult`，並發出 `ServeCounter.Served` 事件。
- `OrderManager` 接收出餐結果、比對客人點單，`ScoreManager` 計算營業額與星星。
- `CustomerManager` 管理客人排隊、入座與離開；`CuttingOrderBridge` 依目前客人的點單啟動對應的切魚流程。
- `SushiFlowBootstrap` 在場景載入時自動掛上結算選單、關卡重置、教學提示等 UI，不需要手動放進場景。

### 編輯器工具選單

上方選單 **Sushi Master** 底下有幾個一鍵設定工具，可以把各系統加到目前開啟的場景：

| 選單 | 用途 |
| --- | --- |
| 把互動加到目前場景 | 加上碰撞框、互動道具與玩家互動元件 |
| 把客人排隊加到目前場景 | 加上客人排隊與點單系統 |
| 把切魚加到目前場景 | 加上切魚小遊戲 |
| 把開場加到目前場景 | 加上開場動畫 |
| 建立選天數選單 | 建立 DAY 選單（每天的人數、時間、星星門檻可在 Inspector 調整） |
| 建立互動測試場景 | 產生 `Test_Interaction.unity` 測試場景 |
| 切魚 UI → 掛到目前場景 | 掛上切魚介面（打包時需要，才會包進字型） |
| VR → … | Cardboard 的 Android 設定（見上方「建置」） |

---

## 小提示

- 選天數的進度會自動存檔。想重來：點場景中的 `DayMenuUI`，在 Inspector 的 `DaySelectMenu` 右上角 ⋮ 選「清除進度」。
- 專案關閉了 Domain Reload，Play 模式中如果程式重新編譯，可能出現一堆錯誤，停止後重新 Play 即可。

## 團隊

| 分工 | 負責內容 |
| --- | --- |
| 互動層與整合 | 輸入、拿取放置、壽司組合、出餐、UI、VR、整合場景 |
| 系統層 | 關卡、客人、點單、計分 |
| 小遊戲 | 切魚、倒茶 |
| 美術 | 餐廳場景與食材模型 |
