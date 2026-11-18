# StarBlog Web

公开博客前台，Next.js 16 App Router，调用 `apps/api` 的 `/api/v1` 契约。

## 本地开发

先启动 API（默认 `http://localhost:5039`），再启动本应用：

```bash
task api:dev
task web:dev
```

或在仓库根目录执行 `task dev`，会通过 goreman 同时启动 API、Admin 和 Web。

Web 开发服务器：<http://localhost:3001>

复制 [`.env.example`](.env.example) 为 `.env.local` 可覆盖站点名和后端地址。Next 会把 `/api`、`/media`、`/feed` 代理到 API；robots 和 sitemap 由 Web 生成。

## 语言

页头的 `EN / 中文` 按钮切换全站中英文。默认中文，偏好保存在 `starblog.locale` Cookie 中一年；切换时重新加载当前页，保留筛选条件与锚点。服务端和客户端使用同一偏好，页面标题、导航、表单和提示文案随之切换。

英文模式下，首页推荐、文章列表、搜索和相关文章优先展示已有英文译文，详情页同步显示译文标题、摘要、正文和目录。缺少译文时回退原文。详情页的 `?lang=en` 可单独指定文章语言，`?lang=original` 强制查看原文；两者都不修改全站偏好，再次切换全站语言时清除单篇覆盖。分类名称、照片说明、评论和友链等没有译文的数据保留原内容，Atom 源仍提供原文。

界面词典集中在 [`lib/i18n.ts`](lib/i18n.ts)，英文词典由 TypeScript 检查是否与中文保持一致。服务端调用 `getI18n()`，客户端调用现有 `AppProviders` 导出的 `useI18n()`；无需额外依赖或语言路由。Cookie 使页面按请求渲染，API 数据仍按语言分别缓存 5 分钟。

自定义站点介绍可配置 `NEXT_PUBLIC_SITE_DESCRIPTION_EN`、`NEXT_PUBLIC_AUTHOR_TITLE_EN`、`NEXT_PUBLIC_AUTHOR_BIO_EN`、`NEXT_PUBLIC_LAB_NAME_EN` 和 `NEXT_PUBLIC_LAB_DESCRIPTION_EN`。未配置英文时保留对应的自定义原文；没有自定义值时使用内置中英文介绍。

语言切换的浏览器回归测试位于 `tests/StarBlog.E2ETests/LanguageNavigationTests.cs`，启动 Web 后设置 `E2E_BASE_URL` 再运行。可用 `E2E_CHROMIUM_EXECUTABLE_PATH` 指定已安装的 Chromium；未设置时使用 Playwright 自带的浏览器。

## 首页布局

首页的服务端入口负责取数，再由 `HomeDesignProvider` 包住整个 `HomeLayout`，统一协调导航、Hero、内容、页脚和自定义面板。其他页面继续使用各自外壳。右下角「自定义首页」按整体方案、外观、页面布局、首尾、内容模块分组；选择即时预览，应用后统一保存，取消、关闭或 Escape 丢弃草稿。「撤销本次修改」恢复本次打开时的配置。每项支持恢复方案默认并标记自定义值；切换预设清空旧覆盖。

「刊物内页」延续编号侧栏、大字封面与刊物排版；「个人书桌」使用顶部紧凑导航、极简签名、联系名片和散落相纸。框架与导航按注册表联动调整，避免不兼容组合。Hero 另提供全幅摄影；当前摄影不可用或加载失败时暂以签名展示，所选配置保持不变。推荐文章、最近文章、兴趣词云、分类、照片和友链均可独立选择变体。推荐文章与照片完整呈现 API 返回的数据；最新文章继续展示前八篇，标题进入全文，旁边按钮独立展开摘要。

四套首页配色为暖纸、冷灰、森林、墨色，各有浅深版本。字体、密度、字号、内容宽度、纹理、边框与阴影均可调整；高级调色分别保存浅深模式的主色、背景色、文字色，并派生其余语义颜色。切换配色清除手动颜色覆盖。首页主题仅作用于 `/` 及其面板 Portal；昼夜模式沿用 `next-themes` 的全站共享设置，面板中先局部预览，应用后才更新全站模式。预设和分享不改变接收者的昼夜模式。

偏好采用 `{ version: 2, preset, overrides }`，只保存不同于方案默认值的覆盖。`lib/home-variant.ts` 管理类型、注册表、预设、白名单解析、关联调整和序列化；`lib/home-theme.ts` 管理配色与运行时变量，首页 CSS Module 只管理主题 token、纹理与焦点等效果。新增变体时注册中英文名称、默认值与兼容关系，再增加独立展示组件并接入类型化映射。主题模式不重复存入首页配置。

新的 `?hc=v2.<Base64URL JSON>` 携带独立配置，优先于本机偏好且不混入接收者 Cookie。旧 `?hv=editorial|desk`、`?fc=deck|rail|catalog|accordion|tilt` 和旧 Cookie 继续可读；旧 desk 迁移到升级后的完整书桌方案。损坏、未知版本、非法字段与颜色安全回退。应用后保存到 `starblog.home-design` Cookie 一年；每次首页配置应用最多新增一条原生 history 记录，保留其他查询参数、锚点与文章摘要状态，不重新获取首页数据。刷新、跨页面返回和切换语言均保留已应用的配置。

分享按钮复制当前预览，不自动保存；接收者可直接应用保存。剪贴板不可用时提供可选中的链接文本。配置、模式和每次打开面板的草稿分别管理，前进后退恢复对应历史中的首页设计。

`pnpm test:home` 覆盖配置迁移、覆盖与恢复、注册选项往返、框架导航兼容、非法配置、配色派生、分享与 URL、三种 Hero 及推荐数据完整渲染。浏览器回归见 `HomeCustomizationTests`，启动 API 后通过 `INTERNAL_API_BASE_URL` 将 Web 指向该实例，再设置 `E2E_BASE_URL`、`E2E_CHROMIUM_EXECUTABLE_PATH` 运行测试；可用 `E2E_HOME_SCREENSHOT_DIR` 保存响应式截图。

## 博客列表风格预览

`/blog` 默认使用折页手记，同时提供活字索引、档案工作台三套独立构图，分别使用 `?bv=library`、`?bv=editorial`、`?bv=studio` 直接预览。右下角悬浮按钮打开风格预览菜单，不占用页头空间；切换会保留查询、分页及显示设置，URL 支持刷新与前进后退。

默认风格与预览开关集中在 `lib/blog-variant.ts`。选定后修改 `BLOG_VARIANT` 并将 `BLOG_PREVIEW` 设为 `false`；此时隐藏切换器，固定使用配置值并忽略 URL 中的 `bv`。三版拥有各自的列表、页头与页脚；文章详情使用三套独立布局，各自组合标题、阅读列和目录展示。覆盖 `/blog` 列表、文章详情与 `/p` 旧链接。主题仅应用于博客外壳及其弹层，离开博客后恢复对应站点区域的布局。

活字索引采用全宽文字条目和展开式分栏目录；折页手记采用不对称跨栏排版和独立目录页，以留白、浅纸色与文字层级组织内容，列表页移除大标题、简介与篇数题头，目录和搜索工具区直接承接站点导航，文章条目不使用逐行边框；档案工作台采用目录、文章索引和摘要预览三栏，小屏选择文章后打开预览对话框。档案索引支持 ↑ / ↓ / Home / End 键选择，预览不会改变 URL 或文章顺序。

`SiteShell` 按路由接入 `BlogLayout`，三套 Header/Footer 分别位于 `index-chrome.tsx`、`folio-chrome.tsx`、`archive-chrome.tsx`。风格上下文与主内容保持稳定，切换外壳不会重置分类展开状态。博客内部文章、相关文章、语言链接和随机文章导航会保留当前 `bv`，canonical 与文章永久链接仍使用原始地址。

保留既有 `bv` 标识以兼容已保存的地址。`view=grid` 表示各设计的展开阅读布局，`view=list` 表示紧凑索引；不强制三版使用同一种卡片网格。

分类默认折叠，直达子分类会展开祖先路径。分类名称搜索临时展示匹配路径，清空后恢复原来的展开状态；前两版在所有尺寸通过目录弹层访问，工作台仅在桌面常驻目录。纯查询与分类逻辑检查使用 `pnpm test:blog`，浏览器回归说明见仓库 `tests/StarBlog.E2ETests/README.md`。

## 文章阅读页

正文 Markdown 由 Next.js 服务端的 `renderArticleMarkdown()` 解析，使用现有 `react-markdown`、`remark-gfm`、`rehype-slug` 和 `rehype-highlight`。同一次 rehype 处理在生成标题 ID 后提取目录，包含实际标题层级、中文、行内代码和重复标题的唯一 ID；纯标点标题补充无冲突的 ID。正文 React 节点和目录数据传入客户端布局，原始 Markdown、高亮和解析器不进入文章页客户端包。模块用 `server-only` 防止意外跨入客户端。

Web 读取文章时携带 `includeToc=false`，API 返回原始 Markdown 并跳过 Markdig 目录生成。API 的开关默认仍为 `true`，兼容其他客户端；后端发布渠道使用的 HTML 渲染继续保留。译文目录直接来自最终选中的译文正文。

详情页由 `BlogPostRenderer` 选择 `IndexArticle`、`FolioArticle`、`ArchiveArticle`，三套组件及各自的桌面、移动目录位于 `components/blog/views`。每套拥有固定的 JSX 和 Tailwind 编排。服务端正文、分享逻辑和阅读定位继续共享，`ArticleReadingProvider` 在布局替换后重新绑定标题与正文。`CommentSessionProvider` 按文章 ID 管理会话，布局切换保留身份输入、验证码、正文、回复对象、倒计时和待审核评论。

目录使用真实标题 ID 的原生锚点链接，支持中文编码、直接打开锚点、刷新与浏览器前进后退。点击后滚动并移动焦点至标题，偏移跟随各风格固定页头的高度。滚动高亮涵盖标题间的长段落和最后一节；图片载入或窗口尺寸改变后重新计算。目录同时显示正文阅读进度，尊重减少动态效果偏好。代码和表格在局部横向滚动，避免撑破手机页面。

折页手记的展开视图支持插图式文章配图：自动从正文提取候选，过滤徽章、二维码等；加载失败、尺寸过小或过长的自动配图会尝试下一张，无合适图片时回退纯文字。主栏在标题后显示图片，窄栏在题头前显示小幅图片，保留不对称节奏。紧凑列表与其他主题仍使用原排版。

搜索工具栏提供「单图 / 拼图」切换，首次访问默认拼图；已有用户保存的显示偏好继续优先。偏好仅保存在当前浏览器中，切换不会提交搜索、改变分页或重新请求文章。拼图最多使用三张不同的候选图，采用主图与两张细节图的组合；两张时并排、一张时回退单图，无图片时保持纯文字。拼图采用裁切填满，完整截图建议使用单图模式。手动指定的配图在两种模式下都优先作为主图，拼图的其余位置使用正文候选图。

后台文章库的「配图」入口支持自动选图、选择正文候选图、上传/填写图片地址、隐藏配图，以及完整显示或裁切填满。设置通过独立的 `PUT /api/v1/posts/{id}/cover` 保存，不改写文章正文或更新时间。列表 API 返回最多八个图片候选而非全文，站内图片走 Next 的响应式图片优化，外站图片只由浏览器直接加载；首行优先加载、后续图片延迟加载，详情页不额外重复插入封面。已有文章默认启用自动选图。

真实公开文章与图片的本地拉取、隔离预览和响应式截图见 [tools/preview/README.md](../../tools/preview/README.md)。

文章正文中未附带链接的图片支持点击或键盘打开预览，提供同文图片切换、缩放、旋转、全屏和新窗口打开原图。预览关闭后焦点回到原图入口；已有链接的图片保留原跳转，无 JavaScript 时仍可通过链接打开图片。

`pnpm test:blog` 还会执行 `tests/article-reading.test.mjs`，覆盖实际 Markdown 渲染后的目录与标题 ID 一致性、重复和空 ID、标题层级、译文、GFM、脚注、代码高亮、安全链接及滚动定位逻辑。浏览器用的 `prepare_blog_fixture.py` 另提供 `/blog/article-reading-fixture`，包含十一种标题、长正文和英文译文，供检查布局、目录跳转与语言切换。

## 搜索页

`/search` 使用站点通用明暗主题，以搜索主视觉、真实分类入口、最近更新和随机阅读组成发现页。输入关键词后显示标题与正文的匹配摘要，保留 API 的相关度排序，每页 12 篇；分页地址保留 `keyword`，新查询回到第一页。搜索接口未提供总数，因此仅显示本页数量，满页时提供下一页，越界页可返回第一页。

搜索框支持 `/` 聚焦、`Escape` 清空、回车提交及加载反馈。分类和最近文章独立降级，搜索失败显示重试入口；所有新增文案纳入中英文词典。摘要仅将 API 的 `<mark>` 分隔符渲染为高亮，其余内容作为文本处理，并移除常见 Markdown 链接和标题符号。

## 样式约定

组件样式使用 Tailwind CSS v4，字号、间距和圆角优先使用标准工具类。可切换方案各自拥有独立组件文件、JSX 和固定布局类；首页、博客与摄影的展示位于各功能的 `views` 目录，首页选择器单独位于 `slots`。禁止通过条件 class、集中 classes 配置、父级风格选择器或条件内联样式，让共享结构切换构图。响应式、交互状态、基础控件 variants 和主题 token 可以共享。内联样式保留运行时摄影坐标、权重字号、文本缩放和 Motion 动画。

独立视图直接声明最终布局，避免先铺设另一视图的基础规则，再用 `&&` 提升优先级覆盖。字体、间距、显隐和截断尽量放在拥有对应节点的 JSX；分页布局由分页组件负责。后代选择器保留给 Markdown 等渲染结果、确需协调的结构或整体动态效果约束。精确网格、运行时计算和特殊属性仍可使用任意值；替换工具类时须核对简写重置、响应式行高、逻辑方向和实际优先级。

响应式宽度使用 Tailwind 默认的 `sm / md / lg / xl / 2xl`；窄屏控件统一使用 `app/globals.css` 中补充的 `xs: 24rem`，不重新添加减一像素断点。普通小字最低使用 `text-xs`，正文和标题优先使用默认字号，行高使用 `leading-normal / relaxed / loose` 等命名尺度；流体标题和运行时字号继续按需计算。普通内外边距使用 `--spacing` 尺度，逻辑方向保持 `pbs / pbe` 等工具类。工作台预览的 JavaScript 媒体查询与 `lg / max-lg` 使用同一个 `64rem` 边界。

基础交互统一从 `components/ui` 导入，沿用 `radix-vega`。Dialog、Sheet、DropdownMenu、Collapsible、Tabs 和 Pagination 均为本地可组合源码；业务组件不直接依赖 Radix。原语保留 Portal、触发器、内容、标题等组合边界，目录、抽屉及设置工具由各方案自行组合。触发器在 hydration 完成后启用，避免语言刷新后首次点击丢失。

首页 `HomeInteractionProvider` 位于替换框架外，按功能与业务 ID 保存摘要展开、分类选择和摄影状态；自定义面板也独立挂载，预览框架不会重建编辑器。博客 `BlogInteractionProvider` 保存未提交搜索与工作台选择，分类展开和搜索由列表控制层保存。列表的展开与紧凑模式是六个独立组件。摄影两种墙面分别调用各自算法，共享上层尺寸缓存、分页、灯箱和滚动恢复。

`pnpm test:architecture` 检查展示层不能读取布局选择上下文、业务层不能直接导入 Radix、样式表达式不能读取风格标识，以及残留 CSS 不得包含布局规则。`UiCompositionTests` 通过真实浏览器验证替换组件后的草稿、选择与数据保留。架构清理记录见仓库 `docs/changes/web-ui-style-architecture-cleanup.md`。

`app/globals.css` 仅保留 Tailwind/shadcn 导入、明暗主题变量、字体、圆角及容器映射、基础层和 Marquee 动画注册。不随布局方案变化的基础容器、标题、摄影主题等工具类组合集中在 `lib/styles.ts`；摄影主题必须同时应用于页面容器和 Portal 弹出层。Markdown 在服务端入口引入 highlight.js 官方主题，正文节点、目录和各阅读方案使用 Tailwind 排版。文章原生 CSS 仅在 `article-native.module.css` 中处理进度条的浏览器伪元素与 WebKit 原生折叠标记。

内联 `style` 仅用于运行时值，例如摄影布局坐标、Motion 动画、分类权重字号及层级缩进。Markdown 表格的对齐由正文数据决定，也保留为运行时样式。浏览器测试使用语义或 `data-*` 定位，不依赖样式类。

## SEO 与分享

所有可索引页面通过 `lib/seo.ts` 生成独立的标题、描述、canonical、Open Graph 和 Twitter 卡片。首页显示「技术、摄影与生活手记 · 站名」，默认介绍面向博客读者；站名、介绍与作者信息可通过 `.env.example` 中的 `NEXT_PUBLIC_*` 配置。公开配置在构建时写入产物，修改后需要重新构建。

- 分类保留 `categoryId`，分页保留 `page` 与非默认 `pageSize`，页面风格参数不会进入 canonical。搜索、非默认排序、无效分类和空结果不参与收录；排序会改变分页内容，因此它保留自己的 canonical，而不是指向内容不同的默认页。
- 文章原文 canonical 使用 `/blog/{slug或id}`；已有译文使用 `?lang=语言代码`。缺少译文时 canonical 回到实际展示的原文。原文与已有译文通过双向 `hreflang` 关联，永久链接、分享信息和结构化数据使用同一个地址。界面语言仍是 Cookie 偏好，不另建界面语言路由；原文目前默认 `zh-CN`。
- 摄影目录 `/photography/catalog` 提供有真实链接的服务端分页，可从照片墙底部进入。照片详情在首屏 HTML 中包含标题、图片和返回链接，浏览器挂载后继续使用原有弹窗。
- 默认分享封面为 `public/og-default.png`，可配置 `NEXT_PUBLIC_OG_IMAGE` 替换。默认封面由品牌 SVG 生成，运行 `node scripts/generate-og.mjs` 可重新生成；照片使用自身缩略图。
- `/robots.txt`、`/sitemap.xml`、`/sitemap-index.xml` 和 `/sitemap-images.xml` 均由 Web 提供，统一使用 `NEXT_PUBLIC_SITE_URL`，不依赖后端的 `host` 配置。主索引包含页面、文章和图片分片；每个内容分片最多 1000 条，API 每页最多读取 100 条。文章使用真实更新时间，栏目不伪造更新时间。站点地图按需生成，数据与边缘响应缓存 5 分钟；数据源异常时返回错误，不发布空的成功结果。Atom 源仍由 API 提供，其站点地址需同步配置后端 `host`。
- `/p/{slug}` 使用 308 永久跳转，保留文章语言和页面风格。不存在的页面由 Next 的 `notFound()` 输出 `noindex`；后端服务异常显示可重试的错误页面，不伪装成文章不存在。

验证命令：`pnpm typecheck`、`pnpm lint`、`pnpm test:seo`、`pnpm build`。新增浏览器测试位于 `tests/StarBlog.E2ETests/SeoTests.cs`，在启动 API/Web 后按该目录 README 的环境配置运行 `--filter FullyQualifiedName~SeoTests`，检查爬虫 HTML、无 JavaScript 的照片页面、译文关系、404、308、分享封面和 XML 分片。
