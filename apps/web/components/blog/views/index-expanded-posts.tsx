"use client"
import { useI18n } from "@/components/app-providers"
import { BlogStyleLink as Link } from "@/components/blog/blog-layout-context"
import { useBlogNavigation } from "@/components/blog/blog-navigation"
import { formatDate } from "@/lib/format"
import { postHref } from "@/lib/routes"
import { ArrowUpRight } from "lucide-react"
import type { BlogCollectionProps } from "../blog-collection-props"

export function IndexExpandedPosts({ posts }: BlogCollectionProps) {
  const { t } = useI18n()
  const { query } = useBlogNavigation()
  return <div>
    <div className="grid grid-cols-[130px_minmax(0,_1fr)_280px_24px] gap-6 py-3.5 [border-block:1px_solid_var(--foreground)] text-xs tracking-[.08em] text-muted-foreground max-xl:grid-cols-[100px_minmax(0,_1fr)_220px_20px] max-xl:gap-5 max-lg:grid-cols-[90px_minmax(0,_1fr)_24px] max-sm:grid-cols-[45px_minmax(0,_1fr)_20px] max-sm:gap-3 max-sm:py-3" aria-hidden="true">
      <span className="max-sm:hidden">{t.indexRecord}</span>
      <span className="hidden max-sm:inline">{t.indexRecordShort}</span>
      <span>{t.title}</span>
      <span className="max-lg:hidden">{t.articleAbstract}</span>
      <span>↗</span>
    </div>
    {posts.items.map((post, index) => <article key={post.id} data-blog-article={post.id} className="group/article [border-bottom:1px_solid_var(--border)]">
      <Link href={postHref(post)} aria-label={`${t.readArticle}: ${post.title}`} className="grid grid-cols-[130px_minmax(0,_1fr)_280px_24px] items-start gap-6 py-7.5 [transition:background_.18s] [&:hover]:bg-muted max-xl:grid-cols-[100px_minmax(0,_1fr)_220px_20px] max-xl:gap-5 max-lg:grid-cols-[90px_minmax(0,_1fr)_24px] max-sm:grid-cols-[45px_minmax(0,_1fr)_20px] max-sm:gap-3 max-sm:py-6">
        <div className="flex flex-col items-start gap-2.5 text-xs text-muted-foreground wrap-anywhere max-lg:row-[span_2] max-sm:gap-2">
          <b className="mb-3 font-mono text-xs font-normal leading-normal text-foreground max-sm:mb-0">{String((query.page - 1) * query.pageSize + index + 1).padStart(3, "0")}</b>
          <span>{post.categoryName || t.posts}</span>
          <time dateTime={post.lastUpdateTime} className="max-sm:[writing-mode:vertical-rl] max-sm:tracking-[.04em]">{formatDate(post.lastUpdateTime)}</time>
        </div>
        <h2 className="wrap-anywhere text-2xl font-bold leading-relaxed tracking-[-.025em] max-sm:text-xl">{post.title}</h2>
        {post.summary ? <p className="line-clamp-4 wrap-anywhere text-xs leading-loose text-muted-foreground max-lg:col-[2] max-lg:row-[2]">{post.summary}</p> : null}
        <ArrowUpRight className="col-[4] mt-1.5 h-5.5 w-5.5 [transition:transform_.18s] max-lg:col-[3] max-lg:row-[1] max-sm:w-4.5" aria-hidden="true" />
      </Link>
    </article>)}
  </div>
}
