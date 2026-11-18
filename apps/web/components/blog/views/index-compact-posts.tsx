"use client"
import { useI18n } from "@/components/app-providers"
import { BlogStyleLink as Link } from "@/components/blog/blog-layout-context"
import { useBlogNavigation } from "@/components/blog/blog-navigation"
import { formatDate } from "@/lib/format"
import { postHref } from "@/lib/routes"
import { ArrowUpRight } from "lucide-react"
import type { BlogCollectionProps } from "../blog-collection-props"

export function IndexCompactPosts({ posts }: BlogCollectionProps) {
  const { t } = useI18n()
  const { query } = useBlogNavigation()
  return <div>
    <div className="grid grid-cols-[130px_minmax(0,_1fr)_24px] gap-6 py-3.5 [border-block:1px_solid_var(--foreground)] text-[.625rem] tracking-[.08em] text-muted-foreground max-[74.9375rem]:gap-5 max-[39.9375rem]:grid-cols-[45px_minmax(0,_1fr)_20px] max-[39.9375rem]:gap-3 max-[39.9375rem]:py-3" aria-hidden="true">
      <span data-mobile-label={t.indexRecordShort} className="max-[39.9375rem]:text-[0] max-[39.9375rem]:after:content-[attr(data-mobile-label)] max-[39.9375rem]:after:text-[.625rem]">{t.indexRecord}</span>
      <span>{t.title}</span>
      <span>↗</span>
    </div>
    {posts.items.map((post, index) => <article key={post.id} data-blog-article={post.id} className="group/article [border-bottom:1px_solid_var(--border)]">
      <Link href={postHref(post)} aria-label={`${t.readArticle}: ${post.title}`} className="grid grid-cols-[130px_minmax(0,_1fr)_24px] items-start gap-6 py-5 [transition:background_.18s] [&:hover]:bg-muted max-[74.9375rem]:gap-5 max-[39.9375rem]:grid-cols-[45px_minmax(0,_1fr)_20px] max-[39.9375rem]:gap-3 max-[39.9375rem]:py-6">
        <div className="flex flex-col items-start gap-2.5 text-[.625rem] text-muted-foreground wrap-anywhere max-[63.9375rem]:row-[span_2] max-[39.9375rem]:gap-2 max-[39.9375rem]:text-[.5625rem]">
          <b className="mb-3 [font:11px_ui-monospace,_monospace] text-foreground max-[39.9375rem]:mb-0 max-[39.9375rem]:text-[.625rem]">{String((query.page - 1) * query.pageSize + index + 1).padStart(3, "0")}</b>
          <span>{post.categoryName || t.posts}</span>
          <time dateTime={post.lastUpdateTime} className="max-[39.9375rem]:[writing-mode:vertical-rl] max-[39.9375rem]:tracking-[.04em]">{formatDate(post.lastUpdateTime)}</time>
        </div>
        <h2 className="wrap-anywhere text-xl font-bold tracking-[-.025em] max-[39.9375rem]:text-lg">{post.title}</h2>
        <ArrowUpRight className="col-[3] mt-[5px] h-5.5 w-5.5 [transition:transform_.18s] max-[63.9375rem]:row-[1] max-[39.9375rem]:w-4.5" aria-hidden="true" />
      </Link>
    </article>)}
  </div>
}
