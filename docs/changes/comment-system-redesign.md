# StarBlog 评论系统改造设计文档

| 字段 | 值 |
|------|-----|
| **Title** | StarBlog 评论系统改造 |
| **Date** | 2026-11-19 |
| **Status** | Accepted（修订 4 审查通过；开放问题沿用软默认，可随时覆盖） |
| **Branch** | `codex/monorepo-foundation` |
| **Scope apps** | `apps/api`, `apps/web`, `apps/admin`（按需）；`apps/web-legacy` 不在范围 |
| **Path** | [`docs/changes/comment-system-redesign.md`](./comment-system-redesign.md) |

---

## Overview

当前公开评论流程强制邮箱 OTP（`POST /api/v1/comments/email-otp` + `EmailOtp`），匿名身份按邮箱复用并回写昵称/网址，回复树无限嵌套，前端硬限制 300 字，身份徽章缺失，且后端「已登录 = 管理员」无法安全引入读者登录与 AI 助手。

本设计按 **PR Plan 顺序**交付（与 Rollout 对齐）：先拆分 Admin/Reader 权限；再去掉验证码并落地访客身份快照、订阅确认、二级回复、长评 Markdown、博主徽章；然后第三方登录；再博主召唤 AI；最后 LLM 审核与读者 AI。核心原则：**访客仍可无登录评论**；**敏感词命中才进审核，未命中立即公开**；**身份只信任服务端鉴权结果**；**历史评论与 ParentId 关系完整保留**。

---

## Background & Motivation

### 现状（代码事实）

| 区域 | 路径 / 类型 | 行为 |
|------|-------------|------|
| 领域模型 | `apps/api/.../Comments/Domain/Comment.cs`、`AnonymousUser` | 评论挂 `AnonymousUserId`；`AnonymousUser.Email` **必填 + 唯一** |
| 发表 | `CommentOperations.AddAsync` / `GetOrCreateAnonymousAsync` | 按邮箱查找匿名用户，**每次提交覆盖** `Name`/`Url`/`Ip` |
| OTP | `CommentEndpoints.Create` → `VerifyOtp`；`GenerateOtpAsync` 写 `IMemoryCache` | 无验证码不能发表 |
| 审核 | `CommentFilter` + `words.json` | 命中 → `IsNeedAudit=true, Visible=false`；未命中 → `Visible=true` |
| 树 | `GetTreeAsync` + `BuildTree` | **只加载 `Visible`**；递归无限嵌套 |
| 通知 | `EnqueueReplyNotificationAsync` + Outbox `comment-reply:{id}` | 经 `AnonymousUser.Email` 发送；无确认态 |
| 前端 | `apps/web/components/blog/comment-section.tsx` | `maxLength={300}`；OTP；pending 挂顶层；三布局共用 |
| 鉴权 | `User`「不区分角色」；遍布 `RequireAuthorization()` | JWT 仅 `user_id`/`user_name`；Audience=`starblog-admin-ui`；`TestAuthHandler` 无 `role` |
| 文章作者 | `Post` **无 Author/UserId** | v1 博主徽章 = 站点 admin |
| LLM / Outbox | `TranslationOperations` 同步；Outbox 仅 `email.send` + DedupKey 过滤唯一索引 | AI 需通用入队与重试语义 |
| Web 凭证 | `lib/api/client.ts` **无** `credentials: "include"`；`next.config.ts` rewrite `/api/*` | 同站 cookie 可行 |

### 痛点

1. OTP 抬高门槛，与「未命中敏感词立即公开」冲突。  
2. 邮箱复用匿名用户使「填别人邮箱」可改历史展示名。  
3. 无限嵌套难读；Pending 回复不进父线程；公开计数易错。  
4. 无法可信标识博主；开放读者登录前若不拆权限，读者 JWT 可打管理写接口。

---

## Goals & Non-Goals

### Goals

1. 访客仅需 **昵称 + 内容**；邮箱可选；去掉发表前 OTP。  
2. 保持敏感词规则：**未命中立即公开；命中进待审**。  
3. 修正访客身份：不再用填写邮箱确认/合并身份或回写历史归因。  
4. 二级展示 + 真实 `ParentId`；「回复 @」；长线程折叠/分页；墓碑不丢子回复。  
5. 服务端可信身份徽章；登录后区分 guest / user / blogger|author / AI。  
6. 长度 FE/BE **5000**；有限 Markdown + 预览；长评折叠。  
7. 路线 A 第三方登录；登录前完成 **reader vs admin** 拆分。  
8. v1 AI：仅授权博主显式召唤；Outbox 异步；防重复可见回复。  
9. 历史兼容；`library` / `editorial` / `studio` 体验一致。

### Non-Goals

- 不改 `apps/web-legacy`。  
- v1 不做：附件、原始 HTML、无限嵌套 UI、全员人工审、邮箱自动认领历史、读者 AI、AI 改文章、LLM 审核（批次 4）。  
- 不引入完整多作者 CMS。  
- 不把翻译 LLM 与评论 AI / 审核混用同一 prompt/失败策略。  
- **不保留长期 `Comments:RequireOtp` 开关**——OTP 代码与 Web 同步删除，靠同发版回滚。

---

## Key Decisions

1. **访客发表：昵称 + 内容必填；邮箱可选；移除 OTP。**  
   Rationale：降低门槛；审核靠敏感词 + 限流/去重。

2. **PR2 唯一访客模型：`Comment.DisplayName` + 可选 `Comment.ContactEmail`；发表路径不再写 `anonymous_user`。**  
   - `AnonymousUserId` 对**新评论**恒为 `null`；遗留行只读。  
   - `AddAsync` **冻结**对 `AnonymousUsers` 的任何 Insert/Update。  
   - **禁止**邮箱合并身份 / 改历史昵称。  
   Rationale：消除 Issue 3 的分叉；与现有 `Email` Required+Unique 解耦。

3. **回复通知权威查找（v1 算法，唯一路径）：**  
   ```
   ResolveNotifyEmail(parentComment):
     email = parent.ContactEmail
             ?? parent.AnonymousUser?.Email   // 仅遗留行
     if email is null/blank → do not notify
     sub = subscription where Email == normalize(email)
     if sub is null OR sub.ConfirmedAt is null → do not notify
     else enqueue to sub.Email
   ```  
   - 展示名 / 身份 **永不**再读 `AnonymousUser.Name`（回填后只用 `Comment.DisplayName`）。  
   - **历史祖父条款**：migration 将每个非空 `anonymous_user.email` upsert 进 `comment_notification_subscription`，`ConfirmedAt = UtcNow`（曾走 OTP，视为已证明邮箱）。新访客必须重新确认。  
   Rationale：身份重写后仍有确定 join；避免「门闩先上、确认流未到」导致全站静默停信（见决策 3b）。

3b. **确认门闩与确认 UX 必须同 release 交付（PR2 API + PR2 Web），不做「雏形门闩」。**  
   - **PR2 API**：订阅表 + endpoints + 确认邮件 + 门闩 + 祖父 migration + 去 OTP。  
   - **PR2 Web（同 release，可同 PR 或紧耦合配对 PR）**：删除 OTP UI/`EmailOtp`；composer「有回复时通知」勾选；薄确认页 `/comments/notify/confirm`。  
   - **不**把去 OTP / 勾选 / 确认页放到依赖 PR3 的 PR4a。  
   - **不**引入 `Comments:RequireNotificationConfirmation=false` 过渡旗；紧急回滚整 release 或热修短路。  
   Rationale：API 先上线而 Web 仍发 `EmailOtp` 会直接打挂发表。

4. **二级展示：`ParentId` + `ThreadRootId`；API 扁平 `replies[]`。**  
   Rationale：移动端可读，保留关系。

5. **父隐藏 → 墓碑占位，不静默丢公开子回复；不用「软隐藏但仍返回正文」。**  
   Rationale：隐私/审核意图与可读性折中。

6. **徽章只来自服务端 `AuthorKind`；claim 类型固定为自定义 `"role"`（非 `ClaimTypes.Role`），与 `RequireClaim("role", ...)` 一致。**  
   Rationale：防伪造；避免 issuer/policy 不一致。

7. **第三方登录：路线 A；Web 凭证 = host-only HttpOnly Cookie + `credentials:"include"`；API 用 JwtBearer `OnMessageReceived` 读 cookie。**  
   - **Bearer 绝对优先：** 仅当请求 **没有** 可用的 `Authorization: Bearer …` 时，才从 `starblog_web_auth` 赋 `context.Token`。实现必须检查 **Authorization 头**，不可仅判断 `context.Token` 是否为空（JwtBearer 在 `OnMessageReceived` 时 Token 尚未从 header 填入；若此时写入 cookie，会 **跳过** header）。  
   - 校验参数与 Bearer 路径相同（单一 JwtBearer）。Admin SPA 继续 `localStorage` Bearer。  
   - **禁止** fragment access_token。  
   - OAuth `redirect_uri` **锁定 Web origin**（见 §5.2）；本地 `Secure=false`。  
   - PR6 **必测**：同时带 admin Bearer + reader cookie → Admin 路由按 **admin** 通过（200），不得被 cookie 覆盖。  
   Rationale：只 Set-Cookie 而不读 cookie → 无 Web 身份；读 cookie 时覆盖 Bearer → 同宿主 Admin SPA 会被 Web cookie 劫持身份。

7b. **公开 Web 上的博主 Admin 身份（徽章 / AI 召唤硬前置）：**  
   - **(A) Web 密码登录写 cookie**：`POST /api/v1/auth/tokens` 增加可选 `delivery=cookie`（或 `setCookie=true`）；校验用户名密码后 `Set-Cookie: starblog_web_auth`（JWT 含该用户真实 `role`，admin 仍为 `admin`），并可同时返回 JSON token 供 Admin SPA。Web `CommentSection` 提供「博主登录」入口走 cookie 模式。  
   - **(B) OAuth 链到已有账号时保留 Role**：若 `ExternalLogin` 链到已存在且 `Role=admin` 的 `User`，签发 cookie JWT 必须仍为 `role=admin`；**禁止**为同一人再 upsert 出一个 `role=reader` 新用户。仅当 provider 用户首次出现且无链接目标时创建 `reader`。  
   - 链接入口：已登录 admin（cookie 或先密码 cookie 登录）后「绑定 GitHub/Discord」；或受控的邀请/匹配策略（v1 以「先密码登录再 bind」为主，避免邮箱自动认领）。  
   Rationale：Admin 后台不发表评论；徽章/AI 必须在公开 `CommentSection` 带 Admin principal 才可验收。

8. **开放读者登录硬前置：Admin/Reader policy；PR1 只加 `User.Role` + claim，不改 `Password` 可空（PR6）。**  
   - 已签发无 `role` 的 admin JWT：**部署后强制重新登录**（7 天 TTL；文档公告）；不做长期「缺 role 也当 admin」双政策（最多允许 **同次发布窗口内** 的紧急 dual-accept，默认关闭）。  
   - `TestAuthHandler` 默认加 `role=admin`；支持 `X-Test-Role: reader` 铸造读者。  
   Rationale：否则读者 token 可写后台；测试与现网 token 会全红。

9. **AI Outbox 合约（见 §6.1）：** DedupKey=`ai-reply:{sourceCommentId}`；重试 = **UPDATE Dead 行**，禁止同 key 再 INSERT；通用 `EnqueueAsync`；handler 幂等。  
   Rationale：现有 Dedup 唯一索引会挡住「再入队重试」。

10. **反垃圾默认值写死进配置节：** `PerMinute=5`，`PerHour=30`，`DuplicateWindowMinutes=10`；键用 `ForwardedHeaders` 后的 `RemoteIpAddress`。  
    内容哈希：UTF-16 trim + 空白折叠后 SHA-256；长度按 UTF-16 `.Length` / JS `string.length`。

11. **`ThreadRootId` / `DisplayName` 强制 migration 回填**（不 lazy）；PR2 即加可空 `user_id` 列。  
12. **`publicCommentCount` = 帖内 `Visible==true` 行数**（含墓碑线程下的可见回复）。  
13. **确认链接：Web 路由**（如 `/comments/notify/confirm?token=`）再调 API 完成确认（更好 UX / 品牌页）。  
14. **博主 DisplayName v1 = `User.Name`**（登录名）；不做站点配置项，除非后续产品要求。  
15. **OAuth 提供商 v1 范围：GitHub + Discord**；微信等另开产品决策（见 Open Questions）。  
16. **保留可选个人主页链接：`comment.url` 列**（MaxLength 512；仅 `http`/`https`）；Create/Web 继续收 `Url?`；响应公开展示可点击链接（`rel=nofollow ugc`）。遗留 `AnonymousUser.Url` 一次性 backfill 到 `comment.url`，之后不再读写匿名表。

---

## Proposed Design

### 高层架构

```mermaid
flowchart TB
  subgraph Web["apps/web Next.js"]
    CS[CommentSection / Thread UI]
    MD[CommentMarkdown allowlist]
    AuthUI[可选登录]
    Confirm[/comments/notify/confirm]
  end

  subgraph API["apps/api"]
    CE[CommentEndpoints]
    CO[CommentOperations]
    ID[Identity Roles + OAuth]
    CF[CommentFilter]
    RL[RateLimit / DuplicateGuard]
    OB[(OutboxMessage)]
    AIH[CommentAiReplyHandler]
    EM[EmailSendOutboxHandler]
    LLM[CommentAi:LLM]
  end

  CS -->|POST /comments 无 OTP cookie可选| CE
  Confirm --> CE
  CE --> RL --> CO --> CF
  CO -->|confirmed subscription only| OB
  CO -->|MentionAi blogger| OB
  OB --> EM
  OB --> AIH --> LLM
  AuthUI -->|OAuth challenge| ID
  ID -->|Set-Cookie HttpOnly| Web
```

### 1. 去掉验证码与访客身份修正（PR2 单一 schema）

#### 1.1 目标 schema（发表路径）

| 列 / 表 | 用途 |
|---------|------|
| `comment.display_name` | 必填快照；MaxLength 64；展示唯一来源 |
| `comment.contact_email` | 可选；仅本条联系/订阅意图；**不做身份键** |
| `comment.url` | 可选个人主页；MaxLength 512；仅 http/https；公开展示 |
| `comment.anonymous_user_id` | 新行 **null**；遗留只读 |
| `comment.user_id` | 可空；登录用户（PR2 建列，PR5/PR6 写入） |
| `comment.author_kind` | 默认 `guest`（PR2 建列；PR5 写 blogger） |
| `comment_notification_subscription` | `email` PK/unique、`confirm_token`、`confirmed_at`、`created_at`、`updated_at` |
| `anonymous_user` | **冻结写入**；保留表供遗留 FK 与祖父 migration 读邮箱 |

**EF migration 步骤（PR2）：**

1. 加 `display_name`（nullable）、`contact_email`（nullable）、`url`（nullable）、`user_id`（nullable）、`author_kind`（NOT NULL DEFAULT `'guest'`）。  
2. Backfill：`display_name` ← `anonymous_user.name`（空则 `'匿名'`）；`url` ← `anonymous_user.url`。  
3. `display_name` → NOT NULL。  
4. 建 `comment_notification_subscription`；祖父：  
   `INSERT … SELECT DISTINCT lower(trim(email)), …, CURRENT_TIMESTAMP FROM anonymous_user WHERE email IS NOT NULL AND length(trim(email))>0`（`ConfirmedAt=now`）。  
5. **不**改 `anonymous_user` 的 Email Required（遗留行仍合法）；新代码路径零写入。

**删除：** `GenerateOtpAsync` / `VerifyOtp` / `POST .../email-otp` / 请求字段 `EmailOtp`。  
**契约：** `UserName` 仍可作请求别名，服务端写入 `DisplayName`；响应 `displayName` + 可选 `url`；过渡期 `anonymousUserName` = `displayName`。

#### 1.2 `EnqueueReplyNotificationAsync` 伪代码（权威）

```csharp
async Task EnqueueReplyNotificationAsync(Comment reply, ct) {
  if (reply.ParentId is null || !reply.Visible) return;
  var parent = await LoadParentWithLegacyAnonymous(reply.ParentId, ct);
  if (parent is null) return;

  // 跳过：同一登录用户；或双方 ContactEmail/遗留邮箱规范化后相同
  var parentEmail = NormalizeEmail(parent.ContactEmail ?? parent.AnonymousUser?.Email);
  if (parentEmail is null) return;

  var sub = await db.CommentNotificationSubscriptions
      .AsNoTracking()
      .FirstOrDefaultAsync(s => s.Email == parentEmail, ct);
  if (sub?.ConfirmedAt is null) return;

  var replierEmail = NormalizeEmail(reply.ContactEmail);
  if (replierEmail is not null && replierEmail == parentEmail) return;
  if (reply.UserId is not null && reply.UserId == parent.UserId) return;

  // 正文/主题用 parent.DisplayName / reply.DisplayName，禁止再读 AnonymousUser.Name
  await outbox.EnqueueEmailAsync(..., to: sub.Email,
      dedupKey: $"comment-reply:{reply.Id}", ct);
}
```

#### 1.3 订阅确认流（与门闩同 PR）

1. 发表时 `NotifyOnReply=true` → 必须带合法 `Email` → 写入 `comment.contact_email`，并 upsert 订阅行（若尚无 `ConfirmedAt`，轮转 `confirm_token`，Outbox 发确认信）。  
2. 亦可单独 `POST /api/v1/comments/notification-subscription` `{ email }`（限流）。  
3. 用户打开 **Web** `/comments/notify/confirm?token=` → Web 调 `POST /api/v1/comments/notification-subscription/confirm` `{ token }` → 设 `ConfirmedAt`。  
4. 未确认：**不发**回复通知（祖父邮箱除外，已 Confirmed）。  
5. Composer：勾选「有回复时通知我」才校验邮箱；提示「请查收确认邮件，确认前不会发送通知」。

#### 1.4 限流与重复内容

配置节 `Comments:RateLimit`：

| Key | Default |
|-----|---------|
| `PerMinute` | `5` |
| `PerHour` | `30` |
| `DuplicateWindowMinutes` | `10` |

- 分区键：`HttpContext.Connection.RemoteIpAddress`（`UseForwardedHeaders` 已启用，见 `WebFrameworkExtensions`）。登录用户可附加 `user_id` 桶。  
- 重复：`SHA256(postId + "\n" + NormalizeContent(content))`，`NormalizeContent` = trim + 连续空白→单空格；窗口内同 IP（或同 user）→ `409 Conflict` ProblemDetails。  
- 长度：`Content` 1..5000（UTF-16 length）。  
- DisplayName：trim 后 1..64；拒绝匹配 `https?://` 或空白-only；允许 Unicode/表情。

#### 1.5 前端（PR2 Web — 与 PR2 API 同 release）

| 变更 | 归属 |
|------|------|
| 删除 OTP 输入 / `useSendCommentOtp` / 请求 `emailOtp` | **PR2 Web** |
| 昵称*、内容*、邮箱可选、**Url 可选**、Notify 勾选 | **PR2 Web** |
| `/comments/notify/confirm` 薄页调 API confirm | **PR2 Web** |
| 线程扁平 / pending 归位 / `publicCommentCount` | **PR4a**（依赖 PR3，另一次同发） |
| Markdown 预览与 5000 | **PR4b** |

发布约束：**PR2 API + PR2 Web 必须同一 release**；不得只上 API。PR4a 不再承担去 OTP。

### 2. 两级评论展示与状态修正

#### 数据模型

```text
Comment
  Id, PostId, ParentId, ThreadRootId
  DisplayName, ContactEmail?, Url?, AnonymousUserId? (legacy), UserId?
  AuthorKind, Content
  Visible, IsNeedAudit, Reason, AiStatus?
  CreatedTime, UpdatedTime
```

- 顶层：`ParentId=null`，`ThreadRootId=Id`（先生成 Id）。  
- 回复：`ThreadRootId = parent.ThreadRootId ?? parent.Id`。  
- **`ThreadRootId` 强制 migration 回填**（迭代至根）；部署前跑校验：每个非空 `ParentId` 可追溯且 `ThreadRootId` 一致。

#### 墓碑查询计划（Issue 9）

```text
1) visibles = Comments WHERE PostId=p AND Visible
2) neededRootIds = visibles.Select(ThreadRootId).Distinct()
3) missingRoots = Comments WHERE Id IN neededRootIds AND NOT Visible
4) assemble threads:
     - visible roots → 正常
     - missingRoots → placeholder (visible=false, placeholder=true, content="")
     - replies = visibles WHERE ThreadRootId=root ORDER BY CreatedTime
        （不含不可见非 root 节点；若需显示「挂到不可见中间节点」的公开回复，仍归入同一 root 扁平列表，replyToDisplayName 用快照或「已隐藏用户」）
5) publicCommentCount = COUNT WHERE PostId=p AND Visible
```

索引：`(post_id, visible)`；`(post_id, thread_root_id, created_time)`。  
**禁止**对大帖 `Include` 全树再内存过滤而不分页；顶层线程分页，`replies` 默认先取 K=20。

#### 读 API

`GET /api/v1/comments/by-post/{postId}` → 线程分页 + `publicCommentCount`（形状同前一版 JSON；`replies` 扁平）。  
`GET /api/v1/comments/threads/{rootId}/replies?page&pageSize`。

**发布约束（Issue 13）：** API 线程形态变更（PR3）与 Web 消费（PR4a）**必须同一 release 部署**；不保留长期双写嵌套 `comments[]`。过渡期内 `comments` 字段可省略或恒 `null`，Web 不得再依赖。`ArticleCommentLink` 只展示 `publicCommentCount`，禁止 `countComments(tree)` 含 pending。

#### Pending / 计数 / 错误

| Bug | 修正 |
|-----|------|
| Pending 不在线程 | 按 `threadRootId` 插入 `replies`；`sessionStorage` 记本地 id |
| 计数 | 角标 = `publicCommentCount`；pending 不加公开数 |
| 加载失败 | `isError` + 重试 |
| 双计 | refetch 后按 id 剔除 pending |

### 3. 博主 / 作者身份徽章

- Claim：`role=admin|reader`（自定义类型名 `"role"`）。  
- Create：Admin → `AuthorKind=blogger`，`UserId` 自 claim，`DisplayName=User.Name`（忽略客户端昵称）；Reader → `user`；匿名 → `guest`。  
- 请求体禁止 `authorKind`。  
- v1 无 per-post author；预留 `Post.AuthorUserId`。  
- **依赖 PR1**（否则「已登录即博主」在读者登录后错误）。  
- **公开页可用前提（Key Decision 7b）：** `CommentSection` 所在浏览器必须持有含 `role=admin` 的 `starblog_web_auth`（密码 cookie 登录和/或 OAuth 链到 admin）。仅靠 Admin SPA 的 Bearer **不能**给公开页徽章/AI；PR5/PR7 验收包含「Web 博主登录后发表带 blogger 徽章 / 可 MentionAi」。  
- Web UI：登录态下隐藏访客昵称伪造区（或只读展示账号名）；未登录仍走访客表单。

### 4. 长评论与有限 Markdown

**`allowedElements`（冻结）：**  
`p`, `ul`, `ol`, `li`, `blockquote`, `a`, `code`, `pre`, `strong`, `em`, `br`, `h1`–`h3`（可选：评论里 h1 降为样式粗体，避免抢页面大纲；**v1 允许渲染为加粗段落，不写入 heading id**）。

**明确禁止（即使启用 `remark-gfm` 也要剥掉）：**  
`img`, `table`, `thead`, `tbody`, `tr`, `th`, `td`, `input`（task list）、`del` 可选禁、raw HTML。

- 使用 `remark-gfm` 时：插件后用 rehype/组件层丢弃禁元素；**禁元素对应源码显示为字面文本**（不静默吞掉整段，避免用户以为发表失败）。  
- 单测：fixtures 快照（表格、任务列表、`<script>`、图片语法）。  
- 链接：`rel="nofollow noopener ugc"`，`target="_blank"`。  
- 不复用 `renderArticleMarkdown`（`server-only` + 文章图片插件）。新建客户端 `CommentMarkdown`。  
- 长评折叠：约 280px / 8 行后「展开」；锚点定位时自动展开。

### 5. 第三方登录（路线 A）与权限

#### 5.1 授权矩阵（Issue 8）

| 路径模式 | Policy |
|----------|--------|
| `GET /api/v1/posts/**`（读）、`GET /api/v1/comments/**`（读）、`GET /api/v1/photos/**`、Site/feed/sitemap、公开 links、`POST /api/v1/site/link-exchanges`、`POST /api/v1/site/initialization`（仅未初始化）、`POST /api/v1/auth/tokens`、OAuth challenge/callback | **Anonymous** |
| `POST /api/v1/comments`、订阅 create/confirm | **Anonymous**（可选带 cookie 身份） |
| `GET /api/v1/users/me` | **Authenticated**（admin 或 reader）；响应含 `role` |
| `POST/PUT/DELETE /api/v1/posts/**`、categories 写、translations 写、photos 写、featured/top、`/api/v1/admin/**`（comments/links/settings/visit-records/publication-channels/runtime）、admin links CRUD、config CRUD | **Admin** |
| 未来：读者改自己的资料、读者召唤 AI | **Reader**（admin 也满足） |

**验收测试（PR1 最低）：**

1. `role=admin` → `POST /api/v1/posts`（或 `GET /api/v1/admin/comments`）**200**。  
2. `role=reader`（`X-Test-Role: reader`）→ 同路由及 `/api/v1/admin/comments` → **403**。  
3. 匿名 → admin 路由 **401**。

**PR1 范围：** `User.Role` 列（默认 `admin` 回填现有行）、签发 claim、全部现有 `RequireAuthorization()` → `RequireAuthorization("Admin")`（`users/me` 除外）、`TestAuthHandler`、文档「部署后 admin 重新登录」。**不**改 `Password` 可空。

**现有 `RequireAuthorization()` 清单位（均改 Admin，除注明）：**

- Comments：`/api/v1/admin/comments` 组  
- Content：posts 写 9 处；categories 写 4 处；`/api/v1/admin/publication-channels`；`.../publications`；`.../deliveries`  
- Media：photos 写 5 处  
- Links：`/api/v1/admin/links`；`/api/v1/admin/link-exchange-requests`  
- Analytics：`/api/v1/admin/visit-records`；`/api/v1/admin/runtime/statistics`  
- Configuration：`/api/v1/admin/settings`  
- Identity：`GET /api/v1/users/me` → **保持任意已认证**

#### 5.2 Cookie 投递 + JwtBearer 消费（唯一 v1 方案）

**API 如何把 cookie 变成 principal（PR6 必做）：** 在现有 `AddJwtBearer` 上配置 `OnMessageReceived`。**权威规则：**

1. 若 `Authorization` 头存在且以 `Bearer `（大小写不敏感）开头且 token 非空 → **不赋值** `context.Token`，让 JwtBearer 默认从 header 取（Admin SPA / 显式 Bearer 胜出）。  
2. 否则（无 Authorization、空、或非 Bearer scheme）→ 才从 `Request.Cookies["starblog_web_auth"]` 读取并赋给 `context.Token`。  
3. **禁止**仅用 `string.IsNullOrEmpty(context.Token)` 作为是否读 cookie 的条件（事件触发时 Token 通常仍为空，会错误覆盖即将解析的 Bearer）。  

`TokenValidationParameters` 与 header 路径完全相同。**不**引入第二套 Authentication scheme，除非后续证明必要。

```csharp
// AuthenticationExtensions — 权威示意（Bearer 优先）
options.Events = new JwtBearerEvents {
  OnMessageReceived = context => {
    var header = context.Request.Headers.Authorization.ToString();
    if (!string.IsNullOrWhiteSpace(header)
        && header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
        && header.Length > "Bearer ".Length) {
      // 保留默认行为：由 JwtBearer 从 Authorization 头取 token
      return Task.CompletedTask;
    }

    if (context.Request.Cookies.TryGetValue("starblog_web_auth", out var cookie)
        && !string.IsNullOrWhiteSpace(cookie)) {
      context.Token = cookie;
    }
    return Task.CompletedTask;
  }
};
```

**PR6 身份优先级验收测试（必做）：**

| 用例 | Authorization | Cookie | 期望 |
|------|---------------|--------|------|
| A | Bearer admin | 无 | Admin 路由 200；principal=admin |
| B | 无 | reader | Admin 路由 403；`/users/me` role=reader |
| C | Bearer admin | reader（或过期/任意） | Admin 路由 **200 且为 admin**（cookie 不得覆盖） |
| D | 无 | admin | 公开 `POST /comments` → `AuthorKind=blogger` |

**OAuth `redirect_uri` 锁定（消除 BFF/rewrite 分叉）：**

| 环境 | redirect_uri（注册到 GitHub/Discord + 代码写死/配置） |
|------|------------------------------------------------------|
| 本地 | `http://localhost:3001/api/v1/auth/external/{provider}/callback`（经 Next rewrite → API；**Set-Cookie 宿主为 :3001**） |
| 生产 | `https://{public-site-host}/api/v1/auth/external/{provider}/callback`（gateway 同宿主反代 `/api/`） |

禁止把 callback 配成 `http://127.0.0.1:5039/...`（cookie 无法给 Web 用）。不再提供「可选独立 BFF 设 cookie」作为一等路径。

```mermaid
sequenceDiagram
  participant B as Browser
  participant W as Next.js :3001
  participant A as API via rewrite
  participant P as GitHub/Discord
  B->>W: sessionStorage 存评论草稿
  B->>W: GET /api/v1/auth/external/github/challenge
  W->>A: rewrite
  A->>P: authorize (redirect_uri=Web origin)
  P->>W: GET .../callback
  W->>A: rewrite callback
  A->>A: Upsert/link User+ExternalLogin; JWT 含真实 role
  A->>B: 302 returnUrl + Set-Cookie starblog_web_auth
  B->>W: 恢复草稿
  W->>A: fetch /api/v1/comments credentials:include
  Note over A: OnMessageReceived 读 cookie → Admin/Reader principal
```

| 项 | 值 |
|----|-----|
| Cookie 名 | `starblog_web_auth` |
| 属性 | `HttpOnly`；`SameSite=Lax`；`Path=/`；**不设 Domain**（host-only）；**`Secure=true` 仅 HTTPS**；**本地 HTTP `Secure=false`** |
| Admin SPA | `Authorization: Bearer` + `localStorage`（不变）；同宿主下浏览器仍可能附带 Web cookie，**靠 Bearer 优先规则**保证身份正确 |
| Web client | `apiRequest`：`credentials: "include"` + CSRF 头 `X-Requested-With: StarBlogWeb` |
| 登出 | `POST /api/v1/auth/logout`（AllowAnonymous 或 Authenticated）清除 cookie |

#### 5.3 博主如何在公开 Web 获得 Admin principal

| 路径 | 行为 |
|------|------|
| **密码 → cookie（主路径）** | `POST /api/v1/auth/tokens` body 增加 `delivery: "cookie" \| "bearer"`（默认 `bearer` 保持 Admin SPA 兼容）。`cookie`：校验成功后 `Set-Cookie`，JWT `role` = 用户真实角色（站点管理员 → `admin`）。Web「博主登录」表单走此模式。 |
| **OAuth 首次** | 无已有链接 → 创建 `User` + `role=reader` + ExternalLogin + cookie。 |
| **OAuth 绑定到 admin** | 用户已持有 admin cookie（或先密码 cookie 登录）后调用 bind；写入 `ExternalLogin` 指向**同一** `User`；之后 OAuth 登录签发 **`role=admin`**。 |
| **禁止** | 因 provider 邮箱碰巧相同而自动把 admin 降级/分裂成第二个 reader 用户；禁止静默覆盖 admin 密码用户。 |

PR5/PR7 验收必须用上述 Web 路径之一，而不仅是 `TestAuthHandler`。

账户：`ExternalLogin(provider, provider_user_id)` unique；**禁止**邮箱自动认领访客评论。

### 6. 评论区 AI 助手（v1）

#### 触发规则（Issue 11）

- 仅当请求用户满足 **Admin** policy。  
- 触发条件：`MentionAi == true` **或** 正文在剥离 fenced/inline code 后存在独立 token `@ai` / `@助手`（不匹配代码内；**blockquote 内也不触发**，避免引用误触）。  
- 非博主发送 `MentionAi: true` → **静默忽略**（不当 403，避免枚举），不入队。  
- `ParentId` 必填且指向**已存在**评论；允许 parent 为 AI 评论（人工再问）；**`AuthorKind=ai` 的评论自身永远不入队**（防连锁）。  
- AI 输出再过 `CommentFilter`；不自动二次 MentionAi。

#### 6.1 AI Outbox 合约（Issue 4）

| 项 | 合约 |
|----|------|
| Type | `comment.ai.reply`（`OutboxTaskTypes.CommentAiReply`） |
| DedupKey | `ai-reply:{sourceCommentId}`（用户那条含召唤的评论 Id） |
| 入队 | 仅在 Create 事务内，经 **通用** `INotificationOutbox.EnqueueAsync(type, payloadJson, dedupKey)`；若同 DedupKey **任意状态已存在** → skip（与现网邮件语义一致） |
| Payload | `postId`, `sourceCommentId`, `targetCommentId`（=ParentId）, `threadRootId` |
| Handler 幂等 | 若已存在 `AuthorKind=ai` 且 `AiSourceCommentId==sourceCommentId`（或等价元数据）→ 视为成功并让 Outbox Succeeded |
| 自动重试 | OutboxProcessor 现有 backoff；**不**新 INSERT |
| 人工重试 | `POST /api/v1/admin/comments/ai-tasks/{sourceCommentId}/retry`（**id = source comment id**）：查找 DedupKey 对应行；仅当 `Dead`（或 Failed 可见态）时 **UPDATE** `Status=Pending, Attempt=0, Locked*=null, LastError=null, NextAttemptAt=now`；若已 Succeeded 且 AI 评论已存在 → 200 幂等；**禁止**再 Insert 同行 |
| 通用入队 | 扩展 `INotificationOutbox`；`EnqueueEmailAsync` 改为调 `EnqueueAsync(EmailSend, …)` |
| 测试 | succeed-once；retry-after-dead 只一条 AI 评论；handler double-run 不双插 |

配置：`CommentAi:LLM`（Endpoint/Key/Model）与 `Translation:LLM` 分离。  
可观测性：日志必含 `dedup_key`、`source_comment_id`、`outbox_id`。Admin 在 PR7 前可通过 DB/日志看 Dead；PR7 提供 retry 与可选「AI 任务」只读列表。

### 7. Admin 与三布局

- Admin 评论审核改 `Admin` policy；展示 `authorKind`/`displayName`。  
- 三布局仍只挂共享 `CommentSection`。

---

## API / Interface Changes

| 变更 | 说明 |
|------|------|
| 移除 OTP | 与 Web 同 release |
| `GET by-post` | 嵌套 → 扁平 threads；**PR3+PR4a 同发** |
| `anonymousUserName` | = `displayName` 别名，一版后删 |
| 新增 | `authorKind`, `threadRootId`, `contactEmail`（不公开展示给其他人——响应中 **对他人省略** contactEmail；仅创建者回显可选）, `replyTo*`, `publicCommentCount`, `aiStatus`, `placeholder` |

端点草案同前，确认确认改为 Web 落地页 + API confirm；AI retry 用 `sourceCommentId`。

Create 请求目标字段：`PostId`, `ParentId?`, `Content`≤5000, `DisplayName`, `Email?`, `Url?`（写入 `comment.url`，http/https）, `NotifyOnReply`, `MentionAi`。

---

## Data Model Changes

1. **comment**：`display_name`, `contact_email`, `url`, `thread_root_id`（PR3）, `author_kind`, `user_id`, 可选 `ai_source_comment_id` / `ai_status`。  
2. **comment_notification_subscription**：见 §1.1；祖父 Confirmed。  
3. **anonymous_user**：冻结写入；表保留。  
4. **user**：PR1 仅加 `role`；PR6 再 `password` 可空 + `external_login` + display/avatar。  
5. **outbox_message**：无表结构变更；新 Type + 通用 Enqueue。

迁移：可空→回填→收紧；`ThreadRootId` 强制脚本 + 校验。

---

## Alternatives Considered

### Alt-1：去掉 OTP 后全员先审 — **否决**（违产品）。

### Alt-2：去 OTP 仍按邮箱 upsert AnonymousUser — **否决**（冒充）。

### Alt-3：仅 CSS 限制嵌套 — **否决**（API/折叠仍差）。

### Alt-4：Better Auth（路线 B）— **不作为首选**（双栈 + 桥接风险）。

### Alt-5：AI 同步 HTTP 等待 — **否决**（超时/重复）。

### Alt-6：Web 用 Bearer fragment / localStorage 而非 HttpOnly Cookie — **否决（v1）**  
XSS 窃取面更大；与「唯一投递方案」冲突。Admin 继续 Bearer 因已是 SPA + 跨端口常态。

### Alt-7：父评论软隐藏但仍下发正文给客户端 — **否决**  
违背拒绝/敏感词隐藏意图；采用无正文墓碑。

### Alt-8：每条评论新建不可变 AnonymousUser 行 vs ContactEmail 列 — **选 ContactEmail 列**  
避免继续依赖 `Email` Required+Unique 表；订阅态独立表更清晰；遗留 AnonymousUser 只读。

### Alt-9：通知确认门闩 feature-flag 默认 false — **不采用为主路径**  
与「同 PR 交付确认流 + 祖父」相比，flag 延长双行为窗口；紧急热修短路除外。

### Alt-10：PR6 使用独立 Cookie 认证 scheme 而非 JwtBearer OnMessageReceived — **暂不采用**  
双 scheme + policy forward 更重；单一 JwtBearer 事件在 **正确检查 Authorization 头** 后读 cookie 即可实现 Bearer 优先。若误用空 `context.Token` 判断则会倒置优先级——以 §5.2 权威示意为准。

### Alt-11：去掉评论 Url 字段 — **否决**  
Web 已有 optionalUrl；冻结 anonymous_user 后应落到 `comment.url`，而非静默丢弃。

---

## Security & Privacy Considerations

| 风险 | 严重度 | 缓解 |
|------|--------|------|
| 读者 JWT 打 Admin API | **高** | PR1 矩阵 + 集成测试 |
| 旧 admin JWT 无 role | **高** | 部署后强制重登；TestAuth 补 claim |
| 伪造徽章 | **高** | 服务端 AuthorKind |
| 邮箱冒充身份 | **高** | ContactEmail 非身份键；DisplayName 快照 |
| Cookie CSRF | **中** | SameSite=Lax + 自定义头校验 |
| 垃圾洪泛 | **中** | 限流默认值 + 去重 + 敏感词 |
| Markdown XSS | **中** | allowlist + 禁 raw HTML |
| AI 注入 / 连锁 | **中** | 剥离 code/quote；AI 评论不入队 |
| 未确认邮箱骚扰 | **中** | 确认门闩；祖父仅 OTP 历史邮箱 |
| contactEmail 泄露 | **中** | 列表响应对他人不返回邮箱 |

---

## Observability

- 日志：创建评论（postId, authorKind, visible, audit, ip hash）；限流；订阅确认；AI handler 的 `dedup_key` / `source_comment_id` / `outbox_id`。  
- 指标：`comments_created_total`、`comments_rate_limited_total`、`comment_ai_tasks{status}`、`comment_notify_skipped_unconfirmed`。  
- **不**保留 `RequireOtp` 指标/开关。  
- AI Dead：结构化日志 + PR7 admin retry；PR7 前运维用 DedupKey 查 `outbox_message`。

---

## Rollout Plan（与 PR Plan 对齐）

| Stage | 对应 PR | 内容 |
|-------|---------|------|
| **0** | **PR1** | Admin/Reader policy、`role` claim、TestAuth、强制 admin 重登 |
| **1a** | **PR2 API + PR2 Web（同 release）** | 去 OTP（API+Web）、DisplayName/ContactEmail/`comment.url`、冻结 AnonymousUser 写、订阅确认全流程、确认页、Notify 勾选、祖父、限流/去重 |
| **1b** | **PR3 + PR4a（同 release）** | ThreadRoot、扁平线程 API、墓碑；Web pending/计数/`publicCommentCount` |
| **1c** | **PR4b** | Markdown + 5000 |
| **1d** | **PR5** | 博主徽章（依赖 Stage 0；**公开验收依赖 PR6 的 Web Admin cookie 或先合 PR6 最小密码 cookie**） |
| **2** | **PR6** | JwtBearer 读 cookie；OAuth；密码 `delivery=cookie`；credentials + CSRF |
| **3** | **PR7** | AI Outbox（公开页召唤依赖 PR6 Admin cookie） |
| **4** | **PR8** | LLM 审核；读者 AI |

**排序说明：** 若希望 PR5 在公开页可手动验收博主徽章，将 **PR6 的「密码 → cookie」最小切片**提前到 PR5 之前（可作 PR5.5 / 并入 PR6 前半）；OAuth 可仍留在完整 PR6。AI（PR7）硬依赖公开 Admin cookie。

功能开关：`Comments:Ai:Enabled`；`Auth:External:*`；限流配置。  
**回滚：** OTP 无长期旗，靠 release 回滚；AI/OAuth 关配置即可。

---

## Open Questions

| # | 问题 | 状态 |
|---|------|------|
| Q1 ThreadRoot 回填 | **已决：强制 migration** | closed |
| Q2 DisplayName 规则 | **已决：1..64；禁 URL；许 Unicode** | closed |
| Q3 博主显示名 | **已决 v1=`User.Name`** | closed |
| Q4 user_id 列 | **已决：PR2 建可空列** | closed |
| Q5 确认链接 | **已决：Web 路由 + API confirm** | closed |
| Q6 国内 OAuth（微信等） | **落地默认：本批只做 GitHub + Discord**；微信等以后单开需求；`ExternalLogin` 保持可扩展 | soft-default |
| Q7 AI 日配额默认 | **落地默认：10 次/博主/日**，可配置 `CommentAi:DailyLimit` | soft-default |
| Q8 publicCommentCount | **已决：Visible 行计数** | closed |
| Q9 祖父历史邮箱为已确认 | **落地默认：祖父=已确认**（曾走 OTP 的邮箱 migration 写入 `ConfirmedAt`）；若要求全体重确认 → 改 migration | soft-default |

---

## References

- `Modules/Comments/*`、`Identity/*`、`Hosting/Authentication/*`、`Notifications/*`、`TranslationOperations.cs`  
- `TestAuthHandler.cs`、`WebFrameworkExtensions` ForwardedHeaders  
- `apps/web/components/blog/comment-section.tsx`、`lib/api/client.ts`、`next.config.ts` rewrites  
- `deploy/gateway` 同宿主 `/api/`（生产）  
- 三布局 `*-article.tsx`

---

## Risks

| ID | 风险 | 严重度 | 缓解 |
|----|------|--------|------|
| R1 | 去 OTP 垃圾增多 | 中 | 限流/去重/敏感词 |
| R2 | 线程 API 与 Web 不同步 | 中 | **强制同 release** |
| R3 | ThreadRoot 回填错 | 中 | migration 校验脚本 |
| R4 | 权限遗漏 | **高** | 矩阵 + 测试 |
| R5 | AI 重复回复 | 中 | Dedup UPDATE 重试 + handler 幂等 |
| R6 | Markdown 过宽 | 中 | allowlist 快照 |
| R7 | 旧 JWT 无 role | **高** | 强制重登 + TestAuth |
| R8 | 确认流未上却开门闩 | **高** | 同 PR2 交付（已决） |
| R9 | OnMessageReceived 误覆盖 Bearer | **高** | 检查 Authorization 头；PR6 用例 C |

---

## Acceptance Mapping

| 验收点 | 落点 |
|--------|------|
| 无验证码 | PR2 |
| 敏感词 pending | 保留 CommentFilter |
| 填他人邮箱不改其身份 | DisplayName 快照；冻结 AnonymousUser 写 |
| 二级回复 + 计数 | PR3/PR4a；publicCommentCount |
| 徽章不可伪造 | PR5 + PR1 roles |
| 读者不可访问 Admin | PR1 矩阵测试 |
| AI 重试不重复 | §6.1 合约 |
| 回复通知有确认且不中断历史合理期望 | PR2 确认流 + 祖父 |

---

## PR Plan

### PR1 — 权限角色拆分（硬前置，先合）

- **Title**: `feat(api): split Admin vs Reader authorization policies`  
- **Affects**: `AuthenticationExtensions`、`IdentityOperations`（`"role"` claim）、`User.Role` migration、**全部**管理向 `RequireAuthorization()`→`Admin`、`users/me` 返回 role、`TestAuthHandler`(+`X-Test-Role`)、Api.Tests 矩阵  
- **Depends on**: 无  
- **Description**: 现有用户回填 `role=admin`；新登录写 claim；**部署说明：admin 重新登录**；不做 Password 可空；不做 OAuth。

### PR2 — 去 OTP、身份快照、订阅确认、限流（API + Web 同 release）

- **Title**: `feat(api,web): remove comment OTP; snapshot identity; confirmed reply notify`  
- **Affects (API)**: Comments 模型/migration（含 `comment.url`）、`CommentOperations`、订阅 endpoints、门闩、限流/去重、删除 otp  
- **Affects (Web / PR2 Web)**: 删除 OTP UI 与 `emailOtp`；Notify 勾选；`/comments/notify/confirm`；可选 Url 字段；types/i18n；**不**改线程树形态  
- **Depends on**: 无（建议 PR1 已合）  
- **Description**: 单一 schema；门闩+确认 UX+去 OTP Web **同一 release**（可 mono-PR 或配对 PR 同发）；祖父 Confirmed；冻结 `anonymous_user` 写入。

### PR3 — 两级线程 API

- **Title**: `feat(api): two-level comment threads with tombstones and public counts`  
- **Affects**: `ThreadRootId` migration/校验、读 API、索引、Accept/Reject 回归  
- **Depends on**: PR2  
- **Description**: 扁平 replies、墓碑查询计划、`publicCommentCount`。

### PR4a — Web 线程 / pending / 计数

- **Title**: `feat(web): consume thread comments API; fix pending and counts`  
- **Affects**: `comment-section` 线程渲染、`features/comments`、`ArticleCommentLink`、三布局冒烟  
- **Depends on**: PR2、PR3；**与 PR3 同 release**  
- **Description**: pending 归入线程；只用 `publicCommentCount`；错误重试。**不再**包含去 OTP / 确认页（已在 PR2 Web）。

### PR4b — Markdown + 5000

- **Title**: `feat(web,api): comment markdown subset and 5000-char limit`  
- **Affects**: `CommentMarkdown`、allowlist 测试、API MaxLength、composer 预览/折叠  
- **Depends on**: PR4a（或与 PR4a 同 PR）  
- **Description**: 冻结 allowlist；禁表格/任务列表/图片。

### PR5 — 博主徽章

- **Title**: `feat(api,web): trusted blogger badges on comments`  
- **Depends on**: **PR1**、PR2；公开页端到端验收依赖 **PR6 密码 cookie（可先合最小切片）**  
- **Description**: Admin principal → AuthorKind=blogger；UI Badge。

### PR6 — Cookie 认证消费 + Web 博主登录 + OAuth

- **Title**: `feat(api,web): JwtBearer cookie auth, web admin login, GitHub/Discord OAuth`  
- **Affects**: `AuthenticationExtensions.OnMessageReceived`（**Authorization Bearer 优先**，见 §5.2）、`auth/tokens` `delivery=cookie`、logout 清 cookie、ExternalLogin、challenge/callback（redirect_uri=Web origin）、`Password` 可空、Web 博主登录/绑定 UI、`credentials:include` + CSRF、草稿 sessionStorage  
- **Depends on**: PR1  
- **Description**: cookie→principal；admin 角色在 Web 可获；OAuth 链到 admin 保留 `role=admin`；不认领访客历史。**必含优先级测试用例 C**（Bearer admin + cookie reader → Admin 200）。

### PR7 — AI Outbox

- **Title**: `feat(api,web): blogger AI replies via Outbox contract`  
- **Affects**: 通用 `EnqueueAsync`、`CommentAiReplyHandler`、触发规则、admin retry by sourceCommentId、Web aiStatus  
- **Depends on**: PR3、PR5、**PR6**（公开页 Admin cookie）  
- **Description**: 落实 §6.1；独立 LLM 配置。

### PR8（后期）— LLM 审核与读者 AI

- **Depends on**: PR6、PR7  
- **Description**: 隔离配置；默认不改变「未命中敏感词立即公开」。

---

*文档结束（修订 4）。*
