# 多语言术语表

> 目的：规定界面文案译成各语言时的固定译法，以及所有语言都保留英文的词。翻译工作流把这里的内容交给模型，并按这张表机械检查译文。
> 适用读者：维护翻译工作流的人（含 AI 助手）。
> 前置条件：读过[多语言支持计划](../plans/localization.md)和[翻译工作流](../operations/l10n-translation-workflow.md)。
> 最后更新：2026-12-11

## 用法

- `Tools/l10n-translate.ps1` 读取下面三张表。改表头或把表拆开会让脚本读不到，只增删行、改单元格。
- **统一写法**：原文出现左列的写法时，所有语言的译文都必须写成右列，大小写也一样。脚本逐条检查，没写对的进入裁决。
- **不翻译**：这些英文在所有语言里原样保留。
- **固定译法**：中文术语在各语言里的固定译法。空单元格表示还没定，先跑 `-Glossary` 把空格补上（见[翻译工作流](../operations/l10n-translation-workflow.md#术语先行)）。译文需要变格、变复数时可以变形，但不能换词。
- 中文写法本身的规定在[术语表](glossary.md#玩家可见术语)，两边冲突时先改中文。

## 统一写法

判定文字和结算特效在游戏里画的是大写英文，所有语言的说明文字都和画面一致。

| 原文写法 | 所有语言写成 | 说明 |
| --- | --- | --- |
| 全 Perfect | ALL PERFECT | 也包括「全P」「全 PERFECT」 |
| 全连 | FULL COMBO | 包括成就名里的「全连」，例如「全连达人」 |
| Perfect | PERFECT | 判定名，任何大小写的原文都写成大写 |
| Great | GREAT | 同上 |
| Good | GOOD | 同上 |
| Bad | BAD | 同上 |
| Miss | MISS | 同上 |
| 星尘 | STARDUST | 个人评级（Ranking Score 的档位） |
| 新星 | NOVA | 同上 |
| 流星 | METEOR | 同上 |
| 银河 | GALAXY | 同上 |
| 星海 | STARFIELD | 同上 |
| 天穹 | ZENITH | 同上 |
| 寰宇 | COSMOS | 同上 |

## 不翻译

原文里出现时原样照抄，大小写不变：

- 判定与偏移：`PERFECT`、`GREAT`、`GOOD`、`BAD`、`MISS`、`FAST`、`LATE`、`CRITICAL`
- 成绩徽记：`FULL COMBO`、`ALL PERFECT`、`FC`、`AP`、`AUTO`、`COMBO`、`SCORE`、`RANKING SCORE`
- 状态印章：`CLEAR`、`FAILED`、`RETIRED`、`PASSED`、`INCOMPLETE`、`PAUSED`、`RANKED`
- 难度名：`EASY`、`NORMAL`、`HARD`、`EXPERT`、`MASTER`、`APPEND`
- 资格与榜单：`Ranked`、`Unranked`、`Ranking Score`、`Best 30`
- 专有名词：`Sonolus`、`Next SEKAI`、`Next RUSH`、`NextRUSH+`、`Open Sekai`、`Open Sekai Atlas`、`GitHub`
- 服务器类型：`SONOLUS`、`WEB`
- 等级前缀：`Lv.`

## 固定译法

| 中文 | 说明 | en | ja | zh-Hant | ko | es | pt-BR | fr | de | it | ru | id | vi |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 谱面 | 玩家选择、游玩的对象（Sonolus 的 level） | Chart | 譜面 | | | | | Partition | Chart | | | | |
| 曲包 | 含谱面、音乐和元数据的文件夹或压缩包 | Package | 楽曲パック | | | | | Pack de morceaux | Songpaket | | | | |
| 曲库 | 本机保存的谱面集合，首页入口之一 | Library | ライブラリ | | | | | Bibliothèque | Bibliothek | | | | |
| 服务器 | 可浏览和下载谱面的 Sonolus 服务器或网页下载站 | Server | サーバー | | | | | Serveur | Server | | | | |
| 打歌 | 玩一局的口语说法，如「返回打歌」 | Play | プレイ | | | | | Jouer | Spielen | | | | |
| 游玩 | 开始一局的按钮 | Play | プレイ | | | | | Jouer | Spielen | | | | |
| 临时游玩 | 未下载的服务器谱面直接开打 | Play Now | そのままプレイ | | | | | Jouer directement | Sofort spielen | | | | |
| 自动演奏 | 系统自动打完整张谱面的模式 | Autoplay | オートプレイ | | | | | Jeu automatique | Autoplay | | | | |
| 手动演奏 | 玩家自己打的模式 | Manual Play | 手動プレイ | | | | | Jeu manuel | Manuelles Spiel | | | | |
| 试听 | 播放一段音乐或音效 | Preview | 試聴 | | | | | Écouter | Anhören | | | | |
| 导入 | 从本地文件添加曲包或资源包 | Import | インポート | | | | | Importer | Importieren | | | | |
| 导出 | 把曲包或档案存成文件 | Export | エクスポート | | | | | Exporter | Exportieren | | | | |
| 资源包 | 可安装的外观与音效资源 | Resource Pack | リソースパック | | | | | Pack de ressources | Ressourcenpaket | | | | |
| 音符皮肤 | 只涉及音符外观的资源类别 | Note Skin | ノーツスキン | | | | | Skin de notes | Noten-Skin | | | | |
| 整合包 | 一键套用的跨类别资源配置 | Bundle | 統合パック | | | | | Pack complet | Bundle | | | | |
| 资源组 | 某个类别下可单独启用的一组素材 | Resource Set | 素材セット | | | | | Lot de ressources | Ressourcenset | | | | |
| 混搭 | 按类别组合不同资源包的页面 | Mix & Match | 組み合わせ | | | | | Combinaison | Mix & Match | | | | |
| 判定 | 单次击打的结果 | Judgment | 判定 | | | | | Jugement | Trefferwertung | | | | |
| 判定延迟 | 设置项：判定时间的偏移 | Judgment Offset | 判定タイミング | | | | | Décalage du jugement | Trefferversatz | | | | |
| 音频延迟 | 设置项：背景音乐的偏移 | Audio Offset | BGMタイミング | | | | | Décalage audio | Audioversatz | | | | |
| 流速 | 设置项：音符下落速度 | Scroll Speed | ノーツ速度 | | | | | Vitesse de défilement | Scroll-Tempo | | | | |
| 划键 | 需要划动的音符 | Flick Note | フリック | | | | | Note flick | Flick-Note | | | | |
| 长条 | 需要按住的音符 | Hold Note | ロングノーツ | | | | | Note longue | Hold-Note | | | | |
| 同时线 | 连接同时击打的音符的辅助线 | Simultaneous Line | 同時押し線 | | | | | Ligne simultanée | Synchronlinie | | | | |
| 连击 | 连续不断的击打数 | Combo | コンボ | | | | | Combo | Combo | | | | |
| 最大连击 | 一局中最长的连击 | Max Combo | 最大コンボ | | | | | Combo max | Max. Combo | | | | |
| 断连 | 连击中断 | Combo Break | コンボ切れ | | | | | Rupture de combo | Combo-Abbruch | | | | |
| 总键数 | 谱面里计分判定的数量 | Total Notes | 総ノーツ数 | | | | | Total de notes | Notenanzahl | | | | |
| 生命值 | 本局或段位的剩余生命 | Life | ライフ | | | | | Vie | Leben | | | | |
| 通关 | 单曲手动演奏成功 | Clear | クリア | | | | | Réussite | Geschafft | | | | |
| 中途退出 | 中途主动离开一局 | Quit | リタイア | | | | | Abandonner | Abbrechen | | | | |
| 重试 | 从头再打同一张谱面 | Retry | リトライ | | | | | Réessayer | Wiederholen | | | | |
| 分数 | 本局成绩 | Score | スコア | | | | | Score | Punktzahl | | | | |
| 成绩评级 | 按分数判定的档位（S、A 等） | Grade | スコアランク | | | | | Rang | Rang | | | | |
| 积分 | 符合条件的成绩获得的榜单积分 | Ranking Points | ポイント | | | | | Points de classement | Ranglistenpunkte | | | | |
| 个人评级 | 由 Ranking Score 决定的档位 | Player Rank | プレイヤーランク | | | | | Rang de joueur | Spielerrang | | | | |
| 评级徽章 | 个人评级对应的图案 | Rank Badge | ランクバッジ | | | | | Badge de rang | Rangabzeichen | | | | |
| 难度 | EASY 到 APPEND 的难度类别 | Difficulty | 難易度 | | | | | Difficulté | Schwierigkeit | | | | |
| 等级 | 难度的数值，如 Lv.30 | Level | レベル | | | | | Niveau | Level | | | | |
| 谱面作者 | 制作谱面的人 | Chart Author | 譜面制作者 | | | | | Auteur de la partition | Chart-Ersteller | | | | |
| 段位 | 一套依次演奏的曲目和挑战规则 | Course | 段位 | | | | | Parcours | Kurs | | | | |
| 段位挑战 | 一次段位尝试 | Course Challenge | 段位挑戦 | | | | | Défi de parcours | Kursversuch | | | | |
| 段位牌 | 首次通过段位取得的奖牌 | Course Medal | 段位メダル | | | | | Médaille de parcours | Kursmedaille | | | | |
| 奖牌 | 可佩戴的收藏 | Medal | メダル | | | | | Médaille | Medaille | | | | |
| 佩戴 | 把奖牌戴在个人信息上 | Equip | 装着 | | | | | Équiper | Anlegen | | | | |
| 成就 | 达成条件后解锁的项目 | Achievement | 実績 | | | | | Succès | Erfolg | | | | |
| 解锁 | 领取已达成的成就 | Unlock | 解除 | | | | | Débloquer | Freischalten | | | | |
| 剪辑 | 保存的谱面片段与练习配置 | Clip | クリップ | | | | | Clip | Clip | | | | |
| 片段 | 选取的时间范围 | Segment | 区間 | | | | | Segment | Abschnitt | | | | |
| 练习序列 | 练习的倍速和重复次数 | Practice Sequence | 練習パターン | | | | | Séquence d’entraînement | Übungsfolge | | | | |
| 练习模板 | 可复用的练习序列 | Practice Preset | 練習プリセット | | | | | Modèle d’entraînement | Übungsvorlage | | | | |
| 金币 | 打歌得到的货币 | Coin | コイン | | | | | Pièce | Münze | | | | |
| 兑换 | 花金币获得商品 | Buy | 交換 | | | | | Acheter | Kaufen | | | | |
| 商店 | 兑换头像、主题和动态背景的页面 | Shop | ショップ | | | | | Boutique | Shop | | | | |
| 头像 | 玩家资料上的图像 | Avatar | アイコン | | | | | Avatar | Avatar | | | | |
| 主题 | 界面配色与卡片形状 | Theme | テーマ | | | | | Thème | Design | | | | |
| 动态背景 | 打歌时的动态背景 | Animated Background | 動く背景 | | | | | Fond animé | Animierter Hintergrund | | | | |
| 个人信息 | 玩家资料、Best 30 和历史的页面 | Profile | プロフィール | | | | | Profil | Profil | | | | |
| 本机档案 | 设备上保存的资料和记录 | Local Data | ローカルデータ | | | | | Données locales | Lokale Daten | | | | |
| 设置 | 设置页 | Settings | 設定 | | | | | Paramètres | Einstellungen | | | | |
