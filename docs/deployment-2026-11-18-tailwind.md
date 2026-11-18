# Tailwind 样式整理发布记录：2026-11-18

2026-11-18 18:30（UTC+8）部署 `v2026.11.18.3`，站点为 <https://blog.deali.cn/>。

## 内容与来源

包含三批 Tailwind 整理：标准工具类替换、博客视图样式归属整理，以及默认断点、字号、行高与间距归一。第三批按用户许可接受轻微布局变化，原来的 10px 小字改为默认 12px，首页侧栏切换点改为 1280px；特殊网格、流体标题与运行时计算继续保留。细节及本地验证见 [第一批](changes/web-tailwind-style-cleanup-batch-1.md)、[第二批](changes/web-tailwind-style-cleanup-batch-2.md)、[第三批](changes/web-tailwind-style-cleanup-batch-3.md)。

- 构建源码：`d721d0c976c243db4d45a0e9775d6a18a3f82cbb`，工作区干净。
- 构建与推送 run：`53e21be3c98f109e`。
- 命令：`python3 deploy/ship-local.py run -v v2026.11.18.3 --skip-deploy -y`，容量检查后执行 `python3 deploy/ship-local.py deploy -v v2026.11.18.3 -y`。
- 服务器发布记录的版本、源码提交和全部镜像摘要已与本地发布 manifest 核对一致。

| 组件 | 镜像摘要 |
| --- | --- |
| API | `sha256:78735cc2bda51ab3db53beaec35ac5398648b81f082e04273493fd814c31662d` |
| Web | `sha256:9d5a829211e0b7410847a411793a6e9df4d9a219b8ce75b54662bbea5e8a8e02` |
| Gateway | `sha256:d5713ee942a9fa1576451f56e737e198452bc1d43acd69da76cfd048271d7ccb` |

## 验收

- 三个应用生产构建及镜像推送通过；服务器 Compose 就绪检查与公网 `/health/ready` 通过。
- 发布脚本的默认首页、后台入口及 SEO 检查通过。
- 切换前后公开文章仍为 687 篇；9 个精选分类、12 张精选照片的 ID 完全一致。
- 公网 Chromium 的 36 个场景全部通过：三套博客两种列表在 375/640/1024/1280px 下的宽度、表头切换及 hydration；三套首页与三套文章布局在 375/1280px 下的加载与宽度。另实际打开并关闭手机工作台预览和首页设置面板，没有提交生产内容或修改持久化偏好。所有场景均返回 200，未发现页面横向溢出或脚本异常。

验收报告及截图位于 Git 忽略目录 `backups/image-deployment-v2026.11.18.3/`。服务器部署记录为 `active-release.json`，发布配方位于 `image-releases/v2026.11.18.3/`。

发布成功并保存、核对服务器 `active-release.json` 后，追加的两次 SSH 状态复查返回 `Permission denied (publickey)`，没有取得更新的容器状态快照。此前 Compose 就绪检查、发布后容器查询及随后全部公网验收均已成功；该认证问题留待后续连接服务器时排查。

## 备份、容量与回退

切换前完整数据库备份为 `/home/deali/projects/starblog-v2/backups/images-20261118T103054Z/data`，同级目录还保存上一份 Compose、环境变量、网关配置和发布记录。此次发布继续使用服务器原有数据库、媒体与私密配置，没有上传本地测试数据。

发布前根分区仅剩约 804MB，完整数据目录约 162MB。核对容器引用后，移除五个可从 registry 重新拉取的历史 StarBlog 镜像缓存，余量增至约 1.2GB；当前线上镜像、其他服务、持久化数据、完整备份与卷均保留。新镜像拉取和备份完成后余量约 942MB，后续仍需安排容量处理。

上一版本为 `v2026.11.18.2`，其镜像仍保留。回退遵循 [镜像发布指南](image-deployment.md)，继续使用当前持久化数据，不得用旧数据库快照覆盖发布后的新增内容。
