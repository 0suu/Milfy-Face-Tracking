# Milfy Face Tracking 2.0

Milfy v1.5.0向けのVRChatネイティブフェイストラッキング設定です。フル追跡・目のみ・オフを選べます。

[VPMパッケージ一覧](https://suu31.net/vpm/) ・ [導入手順と設定](Packages/jp.suu.milfy-ft/README.md)

## 使い方

1. Unity 2022.3のプロジェクトにMilfy本体と本パッケージを導入します。Avatars SDK 3.10.7以上、Modular Avatar、NDMF、BlendShareを使用します。
2. Hierarchyで未導入のMilfyを選び、`Tools/Milfy Face Tracking/Setup` から「複製してセットアップ」を実行します。
3. VRChatの「顔トラ」で「フル」「目のみ」「オフ」のいずれかを選びます。「音声リップシンク」は独立して切り替えられます。

追跡中は手の表情では目を閉じず、しいたけやハイライトなどの装飾は残ります。目のみモードでは口を手の表情で動かせます。

**1.xとは互換性がありません。** 更新前にバックアップし、旧設定を含まないアバターから導入してください。

Milfy本体のFBXやテクスチャは含みません。パッケージのライセンスと第三者の権利は [Third-Party Notices](Packages/jp.suu.milfy-ft/THIRD_PARTY_NOTICES.md) を確認してください。
