# Milfy Face Tracking 2.0

Milfy v1.5.0の顔をVRChatのネイティブフェイストラッキングで動かします。Unity 2022.3、Avatars SDK 3.10.7以上、Modular Avatar、NDMF、BlendShareを使用します。

## 導入

1. VCCに[Milfy FT](https://suu31.net/vpm/)、[Modular Avatar](https://modular-avatar.nadena.dev/ja/docs/intro)、[BlendShare](https://tr1turbo.github.io/BlendShare/)のリポジトリを登録します。プロジェクトにMilfy Face Trackingを追加し、未改変のMilfyをHierarchyに置きます。
2. アバターのルートを選び、`Tools/Milfy Face Tracking/Setup` を開きます。
3. 「複製してセットアップ」を押します。同じ位置に `_FT` 付きの複製ができます。見た目を確認するときはHierarchyで元のアバターを非表示にします。生成したMeshは `Assets/suu_MilfyFT/Generated` に保存されます。元のアバターとFBXはそのままです。Undoで複製を取り消しても生成Meshは残ります。生成先フォルダーは再セットアップでも使います。
4. 複製側のVRC Avatar DescriptorでFace TrackingとEye Lookを確認し、シーンを保存します。公開済みのアバターを複製した場合は、アップロード先のBlueprint IDも確認してください。VRChatのネイティブ入力に対応する機器・アプリを有効にして、Build & Testで確認してください。

## Face Tracking メニュー

初期設定は「Full」です。「Voice Lip Sync」（音声リップシンク）と「Expression Lock」（手の表情の抑制）はどちらもオンです。各設定は保存・同期されます。選択中のモードをもう一度押すと追跡が止まります。

| モード | 追跡範囲 | Expression Lock がオンのときに手で動かせる表情 |
| --- | --- | --- |
| Full | 顔全体 | しいたけやハイライトなどの装飾 |
| Eyes Only | 目のみ | 口・眉・装飾など |
| Off | 追跡停止 | すべて |

口の追跡がないときは「Eyes Only」を選びます。手でウィンクや笑顔を作りながら顔トラも使うときは「Expression Lock」をオフにします。追跡範囲や音声リップシンクの設定は変わりません。手の表情と追跡が重なって目や口が動きすぎるときはオンに戻してください。

「Full」と「Eyes Only」では目の入力があれば実際の視線を追い、入力がないときは自動視線に戻ります。自動瞬きを防ぐため、目の入力がない間はまぶたのセットを無効にします。「Off」にすると顔の追跡と自動の目の動きが止まります。

セットアップ済みのメニュー名は自動で変わりません。以前の2.0開発版で生成したアバターに新しいメニューや舌の補正を追加するには、未導入のMilfyから再セットアップしてください。

## 設定と制限

- SDKの `Use All Tracking Keys` と音声用の `Viseme Blend Shape Face Tracking` を使用します。口トラと音声の重なりを弱めるため `Dampen Visemes` を有効にしています。強さはAvatar Descriptorの `Dampen Amount` で調整できます。「Full」では、舌を出していないときも口を開くほど音声口形と `LipFunnel` の上限を下げ、全開時は0にします。「Eyes Only」や「Off」で手の口形と音声が重なる場合は、メニューの「Voice Lip Sync」をオフにしてください。入力機器が口の値を送信していると、「Eyes Only」や「Off」でもSDKの音声抑制が働く可能性があります。
- 口を丸めるほど、唇のすぼめが重なっても上唇が折れないようにすぼめの上限を下げます。音声の「う」は、すぼめの強さに応じて最大で半分まで抑えます。あごの開きによる制限が強ければそちらを優先します。ほかの音声口形にはすぼめの補正をかけません。
- 標準のBodyと配布データの45形状を使用します。眉は左右別の形状を使い、共通の `BrowInnerUp` は重複防止のため駆動しません。目の見開きと瞳の縮小は連動します。
- [ネイティブの視線入力](https://docs.vrchat.com/docs/vrchat-202642p1)はEye Lookの最大角度に応じて動きます。Milfy標準の角度一式を使っている場合のみ、ビルド時に左右32度、上27度、下24度に広げます。自動視線も同じ範囲を使います。角度や左右連動を個別に調整してある場合はその設定を保ちます。
- まぶたを75%以上閉じると、その目の上下視線に伴うまぶたの動きが徐々に弱まり、完全に閉じると0になります。閉眼補正は眼球の回転には影響しません。
- 口を横に引く入力は左右の標準形状 `mouth_wide_L`・`mouth_wide_R` を最大60%で動かします。口角を下げる入力だけが `MouthSadLeft`・`MouthSadRight` を動かします。
- 「Expression Lock」がオンのとき、追跡する部位に限り、手の表情で動く形状を中立にします。「Full」では、無表情のときにビルド時にBodyに設定した `mouth_Λ` などの口形を保ちます。開口や笑顔、舌出し、音声リップシンクの動きに合わせて、入力5%から50%までの間で元の口形を徐々に弱めます。音声リップシンクがオフのときは音声を無視します。口幅、八重歯、よだれはこの補正の対象外です。抑制をオフにすると、元の口形を弱める処理も止まり、元の表情アニメーションが有効になります。抑制がオンのときは「Full」と「Eyes Only」でAFKアニメーションによる閉眼も抑えます。独自の形状名や追加の顔ボーンを使う場合は対象外です。
- メニューの配置は複製側の `Milfy FT` にあるMA Menu Installerで変更できます。自動生成したBlendshapes Set名とパラメーター名は変更しないでください。
- Avatar Optimizerは任意です。併用する場合はネイティブ顔トラに対応する[1.9.21以降](https://vpm.anatawa12.com/avatar-optimizer/en/docs/changelog/)を使用してください。

## 舌の動き

「Full」でのみ有効です。舌出しの最初の10%は無視します。待機時は `TongueOut` 形状の25%を使い、舌先を約2.7mm引きます。舌を出す途中だけ標準の `tongue_position_up` と `tongue_angle_up` で下唇を越えます。

舌を出すときは、あごの開きから閉口分を引いた値が15%までは口を閉じ気味に保ちます（`tongue_1`）。そこから45%で通常の舌出し（`tongue_2`）、100%で全開（`tongue_3`）になるよう、滑らかにつなぎます。標準形状には唇や歯の動きも含まれるため、舌を出すほどあごの入力を弱め、下唇を引き下げる動きにも上限を設けます。

舌出しの形に合わせて、口角の横への広がりを徐々に抑え、舌先を上げる量も調整します。舌の幅と長さは変えません。この補正は標準の舌出し3種類を使用する設定にビルド時に追加され、元のメッシュと手の表情には影響しません。

口を丸める動きが唇を引き込む分だけ、唇のすぼめと音声リップシンクの上限を下げます。舌出し10～45%で発声時の口形と唇のすぼめの上限を下げ、45%以上で0にします。口とあごの横移動、あごの前進は舌出し75%以上で最大35%に抑えます。

舌先が唇を通るまでは方向入力を抑え、舌出し70～100%で左右・上下の曲げを徐々に反映します。舌を上下左右に動かすには、機器と送信アプリから[対応する入力](https://creators.vrchat.com/avatars/face-tracking/osc/#tracking-key-order)が必要です。[Quest Proの標準入力](https://docs.vrcft.io/docs/tutorial-avatars/tutorial-avatars-extras/compatibility/meta-movement)に上下左右はなく、舌出しは `TONGUE_OUT` が送信される環境で動きます。以前生成したMeshと設定には自動反映されないので、未導入のMilfyから再セットアップしてください。

## 1.xからの移行

2.0は1.xと互換性がありません。1.xを使うプロジェクトは更新前にバックアップしてください。未導入のMilfyからセットアップし直します。既存の設定済みアバターは自動変換されません。

2.0ではJerry's Templates、OSCmooth、従来のFT/v2パラメーターは不要です。旧Milfy FTのPrefabや補償用Animator、旧モード制御を2.0のアバターに重ねないでください。

## クレジットとライセンス

- [ミルフィ Milfy](https://booth.pm/ja/items/6571299) ©有坂みと（@Mito_Arisaka）
- [BlendShare](https://github.com/Tr1turbo/BlendShare) by Triturbo

Milfy本体は付属しません。本パッケージに含まれるシェイプキーの差分データにも[Milfyの利用規約](https://drive.google.com/file/d/1YQ5MfqjJarzst3er1_DUrLo5Cv7Q8-FN/view?usp=sharing)が適用されます。商用利用の際は、上記のMilfyのクレジットを記載してください。

Milfy FTのコードとドキュメントには[MITライセンス](LICENSE.md)が適用されます。[第三者の権利表記](THIRD_PARTY_NOTICES.md)もご確認ください。

[VRChatのFace Tracking仕様](https://creators.vrchat.com/avatars/face-tracking/) ・ [v1.2.0の権利表記](https://github.com/0suu/Milfy-Face-Tracking/blob/1.2.0/Packages/jp.suu.milfy-ft/THIRD_PARTY_NOTICES.md)
