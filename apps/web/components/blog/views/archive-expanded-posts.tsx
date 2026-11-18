"use client"
import { useI18n } from "@/components/app-providers"
import { BlogStyleLink as Link } from "@/components/blog/blog-layout-context"
import { useBlogNavigation } from "@/components/blog/blog-navigation"
import { formatDate } from "@/lib/format"
import { postHref } from "@/lib/routes"
import { ArrowUpRight } from "lucide-react"
import type { BlogCollectionProps } from "../blog-collection-props"

export function ArchiveExpandedPosts({ posts, selected, rowRefs, select, keyboardSelect }: BlogCollectionProps) {
  const { t } = useI18n()
  const { query } = useBlogNavigation()
  return <div>
    {posts.items.map((post, index) => <article key={post.id} data-blog-article={post.id} data-selected={selected?.id === post.id} className="relative grid min-w-0 grid-cols-[30px_minmax(0,_1fr)] gap-x-2.5 py-4.5 pr-11.5 pl-4.5 [border-bottom:1px_solid_var(--border)] data-[selected=true]:bg-accent data-[selected=true]:[box-shadow:inset_3px_0_0_var(--primary)] [&:hover]:bg-muted max-lg:py-5 max-sm:grid-cols-[24px_minmax(0,_1fr)] max-sm:gap-1.5 max-sm:pl-3">
      <span className="pt-1 font-mono text-xs font-normal leading-normal text-muted-foreground">{String((query.page - 1) * query.pageSize + index + 1).padStart(3, "0")}</span>
      <div>
        <h2 className="wrap-anywhere text-sm/loose font-medium max-lg:text-base/6 max-sm:text-sm/5">
          <button type="button" className="block w-full cursor-pointer text-left" ref={(element) => {
            if (element) rowRefs?.current.set(post.id, element)
            else rowRefs?.current.delete(post.id)
          }} aria-label={`${t.previewArticle}: ${post.title}`} aria-pressed={selected?.id === post.id} aria-controls="blog-archive-preview" onClick={(event) => select?.(post, event.currentTarget)} onKeyDown={(event) => keyboardSelect?.(event, index)}>
            {post.title}
          </button>
        </h2>
        <div className="mt-2 flex flex-wrap items-center gap-2.5 font-mono text-xs font-normal leading-normal text-muted-foreground"><span>{post.categoryName || t.posts}</span><time dateTime={post.lastUpdateTime}>{formatDate(post.lastUpdateTime)}</time></div>
        {post.summary ? <p className="mt-2 line-clamp-2 text-xs leading-loose text-muted-foreground">{post.summary}</p> : null}
      </div>
      <Link href={postHref(post)} className="absolute top-4.5 right-3 flex h-7 w-7 items-center justify-center text-muted-foreground" aria-label={`${t.readArticle}: ${post.title}`} title={t.readArticle}><ArrowUpRight className="size-4" /></Link>
    </article>)}
  </div>
}
