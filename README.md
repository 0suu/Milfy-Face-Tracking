# Milfy Face Tracking 2.0

Milfy v1.5.0向けのVRChatネイティブフェイストラッキング設定です。追跡範囲を切り替えて使えます。

[VPMパッケージ一覧](https://suu31.net/vpm/) ・ [導入手順と設定](Packages/jp.suu.milfy-ft/README.md)

## 使い方

1. Unity 2022.3のプロジェクトにMilfy本体と本パッケージを導入します。Avatars SDK 3.10.7以上、Modular Avatar、NDMF、BlendShareを使用します。
2. Hierarchyで未導入のMilfyを選び、`Tools/Milfy Face Tracking/Setup` から「複製してセットアップ」を実行します。
3. VRChatの「Face Tracking」で「Full」（顔全体）、「Eyes Only」（目のみ）、「Off」（追跡停止）を選びます。「Voice Lip Sync」で音声リップシンクを切り替えられます。

「Expression Lock」は初期値オンで、手の表情と追跡が干渉するのを防ぎます。「Eyes Only」では手の表情で口を動かせます。顔トラ中も手でウィンクしたいときは「Expression Lock」をオフにしてください。

**1.xとは互換性がありません。** 更新前にバックアップし、旧設定を含まないアバターから導入してください。

## クレジットとライセンス

- [ミルフィ Milfy](https://booth.pm/ja/items/6571299) ©有坂みと（@Mito_Arisaka）
- [BlendShare](https://github.com/Tr1turbo/BlendShare) by Triturbo

Milfy本体は付属しません。本パッケージに含まれるシェイプキーの差分データにも[Milfyの利用規約](https://drive.google.com/file/d/1YQ5MfqjJarzst3er1_DUrLo5Cv7Q8-FN/view?usp=sharing)が適用されます。商用利用の際は、上記のMilfyのクレジットを記載してください。

Milfy FTのコードとドキュメントには[MITライセンス](Packages/jp.suu.milfy-ft/LICENSE.md)が適用されます。[第三者の権利表記](Packages/jp.suu.milfy-ft/THIRD_PARTY_NOTICES.md)もご確認ください。
