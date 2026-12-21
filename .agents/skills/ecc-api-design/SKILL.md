---
name: ecc-api-design
description: AutoTubeのHTTP API、収集アダプター、ページング、制限、エラー処理の設計とレビューで使用する。
license: MIT
---

# AutoTube · APIの確認

## API Design Checklist

Before shipping a new endpoint:

- [ ] Resource URL follows naming conventions (plural, kebab-case, no verbs)
- [ ] Correct HTTP method used (GET for reads, POST for creates, etc.)
- [ ] Appropriate status codes returned (not 200 for everything)
- [ ] Input validated with schema using the project’s request contracts
- [ ] Error responses follow standard format with codes and messages
- [ ] Pagination implemented for list endpoints (cursor or offset)
- [ ] Authentication required (or explicitly marked as public)
- [ ] Authorization checked (user can only access their own resources)
- [ ] Rate limiting configured
- [ ] Response does not leak internal details (stack traces, SQL errors)
- [ ] Consistent naming with existing endpoints (camelCase vs snake_case)
- [ ] Documented (OpenAPI/Swagger spec updated)

既存の公開契約と対応する項目に適用する。外部API側の仕様は公式資料を参照する。複数チャンネルで共有する検索枠とチャンネル単位の原価は別管理。ページの追加取得ごとに上限を確認し、拒否時は次回時刻を返す。初回観測、ゼロ、欠測を区別する。リトライの前に、同一要求の副作用と結果不明時の復旧手段を確認する。

Adapted from affaan-m/ECC (794513ac4b188d2bca645a9e44e258c89c8ba92e). See third_party/ecc/LICENSE.
