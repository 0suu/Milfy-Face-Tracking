# Milfy Face Tracking 2.0

Milfy v1.5.0向けのVRChatネイティブフェイストラッキング設定です。フル追跡・目のみ・オフを選べます。

[VPMパッケージ一覧](https://suu31.net/vpm/) ・ [導入手順と設定](Packages/jp.suu.milfy-ft/README.md)

## 使い方

1. Unity 2022.3のプロジェクトにMilfy本体と本パッケージを導入します。Avatars SDK 3.10.7以上、Modular Avatar、NDMF、BlendShareを使用します。
2. Hierarchyで未導入のMilfyを選び、`Tools/Milfy Face Tracking/Setup` から「複製してセットアップ」を実行します。
3. VRChatの「顔トラ」で「フル」「目のみ」「オフ」のいずれかを選びます。「音声リップシンク」は独立して切り替えられます。

追跡中は手の表情では目を閉じず、しいたけやハイライトなどの装飾は残ります。目のみモードでは口を手の表情で動かせます。

**1.xとは互換性がありません。** 更新前にバックアップし、旧設定を含まないアバターから導入してください。

## クレジットとライセンス

- [ミルフィ Milfy](https://booth.pm/ja/items/6571299) ©有坂みと（@Mito_Arisaka）
- [BlendShare](https://github.com/Tr1turbo/BlendShare) by Triturbo

Milfy本体は付属しません。本パッケージに含まれるシェイプキーの差分データにも[Milfyの利用規約](https://drive.google.com/file/d/1YQ5MfqjJarzst3er1_DUrLo5Cv7Q8-FN/view?usp=sharing)が適用されます。商用利用の際は、上記のMilfyのクレジットを記載してください。

Milfy FTのコードとドキュメントには[MITライセンス](Packages/jp.suu.milfy-ft/LICENSE.md)が適用されます。[第三者の権利表記](Packages/jp.suu.milfy-ft/THIRD_PARTY_NOTICES.md)もご確認ください。
