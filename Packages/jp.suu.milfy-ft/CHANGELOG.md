# Changelog

## 2.0.0

- 舌出し時の小さな開口に反応しすぎる問題を緩和。開口入力15%までは閉じ気味に保ち、45%で通常の舌出しになるよう調整
- Milfy標準のEye Lookでネイティブ視線の動きが小さすぎる問題を緩和し、視線入力がないときの自動視線を維持
- フル追跡でもアバターごとの普段の口形を保ち、開口や笑顔、発声などに合わせて弱めるように変更
- 口を横に引く動きと口角を下げる動きを左右別々に分離
- 上下を見ながらまばたきしたときに目頭に残る隙間を抑制
- 唇のすぼめと音声の「う」が重なったときに上唇の中央が折れる問題を緩和
- 方向入力に対応した機器で舌先を左右と上下に動かせるように変更（45形状）
- 口の開きに合わせて標準の `tongue_1`～`tongue_3` をつなぎ、舌を出す途中の動きと唇・あごの重なりを調整
- 口を丸める動きと音声の「う」やすぼめが重なったときに、唇の左右が交差するのを抑制
- VRChat SDKのネイティブ顔トラへ移行し、旧テンプレートとFT/v2の依存を削除
- Full・Eyes Only・Offを切り替え、手の表情のうち追跡と干渉する動きだけを抑制
- 「Face Tracking」メニューに追跡範囲と「Voice Lip Sync」の切り替えを追加
- 「Expression Lock」（初期値オン）をオフにすると、顔トラを続けながら手の表情を使えるように変更
- 1.xとの互換性を終了。未導入のMilfyから再セットアップが必要

## 1.2.0 - 2026-10-26

- BlendShareを41形状へ拡張し、見開きと瞳孔・黒目・ハイライトの連動縮小に対応
- 既存Shape Adapterで見開きを駆動し、追跡停止時の解除と値の加算防止を追加
- セットアップ済みMeshの更新メニューを追加（元Mesh・設定値を保持、Undo対応）

## 1.1.0 - 2026-08-03

- `mouth_Λ = 70`、`mouth_narrow = 45` を標準の既定口として判定し、標準Milfyだけで口補償を選択できるよう変更
- 口補償を明示的に無効化した場合は、補償用アセットとModular Avatarコンポーネントを生成しないよう変更
- `Viseme` を優先する3状態の補償Controllerへ変更し、音声リップシンクとの競合を修正
- 1引数の `MilfyFtSetupService.Setup` を非推奨化し、口補償の有無を明示する2引数版を推奨
- Face TrackingのMerge Animator priorityを1000、口補償を900へ変更
- `Gaze Sync` を視線方向だけへ適用し、左右のまぶたとウィンクへ影響しないよう変更
- 不要な `Blink Sync` と旧まぶたProxy出力を削除し、Jerry標準の平滑化済みまぶた出力へ統一
- オプションの `Eye Smile Correction` と設定トグルを追加
- Expression MenuからJerry's TemplatesのVRCFT Debugメニューを開けるよう変更
- Milfy v1.5.0初期構成との合成時のExpression Parameters使用量を234 / 256 bitsへ更新

## 1.0.0 - 2026-07-28

- Milfy 専用の `Milfy_FT.prefab` を追加
- 元のGameObjectとFBXを変更せず複製側へ導入するセットアップウィンドウを追加
- Milfy用の39形状BlendShareデータを追加
- Jerryの平滑化済みProxy値から未使用6形状を駆動する補正レイヤーを追加
- FT DebugのBlendshape Syncを配布39形状に限定
- 未対応の舌方向・Roll用量子化パラメーターをLocal Only化し、クリーンMilfyで255/256 bitsに調整
- Jerry's Templates 7.0.5 の眼球回転用 OSCmooth 生成アニメーション24個を収録
- `FT/Debug` を Local Only に設定
