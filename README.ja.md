<img src="docs/images/app-icon.png" width="96" alt="Open Sekai Atlas のアイコン" />

# Open Sekai Atlas

[简体中文](README.md) · [English](README.en.md) · **日本語**

Open Sekai Atlas は、コミュニティの創作譜面を中心にしたオープンソースの落下型音楽ゲームです。ゲーム内で譜面を検索・試聴・ダウンロードでき、手持ちの譜面パッケージを読み込むこともできます。ライブラリに入れた譜面はオフラインで遊べます。Android と iOS / iPadOS に対応し、すべての機能が無料で、広告も会員制もありません。

本プロジェクトは上流の [cubeww/OpenSekai](https://github.com/cubeww/OpenSekai) を大規模に作り直し、拡張したものです。

**現在のバージョン 1.1.5** · [ダウンロード（Android / iOS）](https://github.com/Whirlw/opensekai-atlas/releases) · [譜面の遊び方](docs/guides/play-a-chart.md)

ゲームの画面は日本語に対応しています。リンク先のドキュメントの多くは中国語です。

## 機能

### モダンな UI

ダークでフラットな画面で、アクセントカラーと光は表示中のジャケットに合わせて変わります。ホーム、ライブラリ、サーバー、リザルト、ショップは同じカードとボタンでできていて、ページ送り・展開・タップには短く弾むアニメーションが付きます。起動画面、リザルト、段位認定、実績解除にはそれぞれ演出があります。ショップの 12 種類のテーマで配色とカードの形を変えられます。[UI スタイルガイド](docs/reference/ui-style-guide.md)

<img src="docs/images/promo/ja/ui.webp" width="640" alt="新しい UI：ライブラリ、サーバー、ショップ、設定などの画面" />

### ゲーム内で譜面を探す

Sonolus サーバーを追加すると、おすすめの欄を眺めたり、キーワードや詳細検索で譜面を探したりできます。詳細ページでは試聴、コメント、ランキングを確認でき、そのままダウンロード、更新、プレイできます。ダウンロードしていない譜面も一時的にプレイでき、遊んだあとライブラリに保存できます。譜面配布サイトも追加できます。[サーバーの使い方](docs/guides/server-chart-downloads.md)

<img src="docs/images/promo/ja/servers.webp" width="640" alt="Sonolus サーバーを追加してコミュニティ譜面を探し、試聴・ダウンロード・プレイ" />

### Next SEKAI 系譜面にネイティブ対応

Open Sekai の譜面パッケージと、Next SEKAI、Next RUSH、NextRUSH+ の譜面に対応しています。Next SEKAI 公式サーバーの譜面はそのままプレイすることも、ライブラリにダウンロードすることもできます。内蔵エンジンはソフラン、曲がったロングノーツ、カラーガイド線、下フリック、ダメージノーツに対応しています。互換性チェックを通った動くステージやノーツの高さが 0 でない譜面は、標準で Next SEKAI エンジンで再生します。[サーバーでのプレイとダウンロード](docs/guides/server-chart-downloads.md) · [NextRUSH+ 互換リスト](docs/architecture/next-rush-compatibility.md) · [譜面パッケージ形式](docs/architecture/chart-package.md)

<img src="docs/images/promo/ja/charts.webp" width="640" alt="Next SEKAI 系譜面：カラーガイド線、下フリック、ダメージノーツ" />

### リソースパックと操作感

リソースパックを読み込み、ノーツ、ヒット演出、判定、レーン、HUD、効果音、背景をカテゴリごとに差し替えられます。複数のパックを組み合わせることもできます。ノーツ速度、判定タイミング、同時押しライン、2D MV の明るさ、音楽と効果音の音量を調整できます。フレームレートは画面に合わせるか、90、120、144、165、185、240 FPS に設定でき、実際の動作は端末によります。ProMotion 対応の iPhone と iPad は 120 Hz で動きます。[リソースパック画面](docs/architecture/resource-pack-screen.md) · [設定項目](docs/reference/live-settings.md)

<img src="docs/images/promo/ja/skins.webp" width="640" alt="リソースパック：ノーツ、ヒット演出、判定、背景" />

### Ranking Score と実績

リザルトにはスコア、ランク、最大コンボ、判定の内訳が表示されます。手動でプレイした記録は端末に保存され、ベスト 30 譜面の合計が Ranking Score になり、帯ごとのランクバッジで表示されます。プレイすると実績、メダル、アイコンも解除されます。[実績のルール](docs/reference/achievement-rules.md)

<img src="docs/images/promo/ja/ranking.webp" width="640" alt="ALL PERFECT のリザルト、Ranking Score のランク、実績" />

### 段位

いくつかの譜面と合格条件を組み合わせて段位を作り、続けて挑戦し、合格すると段位メダルがもらえます。段位は短いテキストとしてコピーして共有でき、受け取った人は貼り付けるだけで保存できます。段位をコピーしてからゲームに戻ると、読み込むかどうかを確認されます。

<img src="docs/images/promo/ja/dan.webp" width="640" alt="段位を自由に作ってシェア" />

### その他

- **手動プレイとオートプレイ**。タップ、ロングノーツ、フリック、トレースを手動で攻略するほか、オートで譜面全体の演出を眺めることもできます。プレイ中に一時停止、再開、リトライができます。
- **クリップ練習**。譜面の一部を切り出し、速度の段階を決めて繰り返し練習できます。
- **ショップ**。プレイで得たコインでアイコン、テーマ、動く背景と交換できます。
- **ライブラリの管理**。譜面パッケージの読み込み、書き出し、削除、タイトル・レベル・更新日順の並べ替え、グリッド表示とリスト表示の切り替えができます。並び順、グループ、表示形式は記憶されます。Open Sekai の譜面パッケージ（`.oskp`、またはその形式の `.zip`）に対応し、デスクトップのエディタではフォルダも読み込めます。
- **Ranked 譜面の申請**。ほかの Sonolus サーバーの譜面は、このリポジトリの issue で収録を申請できます。承認されると次のバージョンで Ranked になり、記録が Ranking Score に入ります。[Ranked の申請](CONTRIBUTING.md#申请-ranked)
- **段位メダルの特注**。完成させた段位のために、専用に描いた特別な段位メダルを申請できます。承認されると次のバージョンで反映されます。[段位の特別メダル](CONTRIBUTING.md#段位特殊奖牌)
- **リソースパックエディタ**。ブラウザでリソースパックを作成・編集でき、譜面を再生しながらノーツ、判定文字、ヒット演出をプレビューできます。完成したら ZIP を書き出してゲームに読み込みます。[オンラインで使う](https://opensekai-skin-editor.pages.dev/) · [ソースコード](https://github.com/Whirlw/opensekai-skin-editor)

## はじめかた

1. [GitHub Releases](https://github.com/Whirlw/opensekai-atlas/releases) から、使う端末向けのファイルをダウンロードします。
   - **Android**：`OpenSekaiAtlas-v<バージョン>.apk` をそのままインストールします。Android 8.0（API 26）以降の ARM64 端末向けです。
   - **iOS / iPadOS**：`OpenSekaiAtlas-v<バージョン>-unsigned.ipa` をダウンロードします。iOS 16.0 以降が必要です。App Store では配信しておらず、ipa は未署名です。Sideloadly、AltStore、SideStore で自分の Apple ID で署名してインストールしてください（無料アカウントは 7 日ごとに再署名が必要です）。TrollStore に対応した端末ならそのままインストールできます。[iOS のインストール](docs/operations/ios-build.md#安装)
2. 譜面パッケージがあれば、ホームから「ライブラリ」を開き、「インポート」で `.zip` または `.oskp` ファイルを選びます。新しい譜面を探すときは、ホームから「サーバー」を開いて使っている Sonolus サーバーを追加し、譜面の詳細ページからダウンロードまたはプレイします。[サーバーの使い方](docs/guides/server-chart-downloads.md)
3. ライブラリで手動かオートを選びます。初めて遊ぶときは「設定」でノーツ速度と判定タイミングを調整できます。

## ソースから実行する

**Unity 6000.7.0f1** でリポジトリを開き、`Assets/Game/Scenes/Library.unity` を開いて Play を押します。[環境と実行](docs/getting-started/build-and-run.md) · [Android ビルド](docs/operations/android-build.md) · [iOS ビルド](docs/operations/ios-build.md) · [開発ドキュメント](docs/README.md) · [貢献と issue の書き方](CONTRIBUTING.md)

## ライセンス

コードは MIT ライセンス、源ノ角ゴシック（Source Han Sans）は SIL Open Font License 1.1 です。同梱のアートとオーディオは自作または CC0 で、サードパーティのライブラリと素材はそれぞれのライセンスで配布しています。コミュニティの譜面パッケージに含まれる音楽、譜面、ジャケットはそれぞれの権利に従います。[MIT ライセンス](LICENSE) · [素材の出典一覧](docs/operations/asset-provenance.md)
