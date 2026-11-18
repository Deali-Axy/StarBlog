"use client"
import { useI18n } from "@/components/app-providers"
import { useBlogNavigation } from "@/components/blog/blog-navigation"
import { blogThemeClassName } from "@/lib/blog-theme"
import { cn } from "@/lib/utils"
import type { ComponentType } from "react"
import type { BlogCollectionProps } from "./blog-collection-props"
import type { BlogDesignProps } from "./blog-design-shared"
import { IndexCompactPosts } from "./views/index-compact-posts"
import { IndexControlPanel as ControlPanel } from "./views/index-control-panel"
import { IndexExpandedPosts } from "./views/index-expanded-posts"
import { BlogBreadcrumb, BlogDirectory, BlogFilters, BlogResults } from "./views/index-parts"
export function IndexDesign(props: BlogDesignProps) {
  const { t } = useI18n()
  const { query } = useBlogNavigation()
  const Posts = collections[query.view]
  const { posts, title, path } = props
  return <div data-blog-variant="library" data-blog-design="index" className={cn(blogThemeClassName("library"), "min-h-[calc(100dvh_-_8rem)] [border-block:1px_solid_var(--border)] motion-reduce:[&_*]:[transition:none]! motion-reduce:[&_*]:animate-none! motion-reduce:[&_*]:scroll-auto!")}><div data-blog-layout="index" className="w-[min(100%_-_64px,_1280px)] mx-auto pb-12 max-lg:w-[calc(100%_-_48px)] max-sm:w-[calc(100%_-_32px)] max-sm:pb-8">
    <header className={"grid grid-cols-[minmax(0,_1fr)_210px] items-end gap-10 pbs-14 pbe-10 2xl:pt-16 max-lg:grid-cols-[minmax(0,_1fr)_170px] max-lg:gap-6 max-sm:block max-sm:relative max-sm:py-8 max-sm:pr-15"}>
      <div>
        <p className={"text-xs tracking-[.18em] mb-4.5 max-sm:mb-4"}>{t.indexEyebrow}</p>
        <h1 className={"text-[clamp(64px,_8.3vw,_120px)] font-bold tracking-[-.075em] leading-tight wrap-anywhere [&:lang(en)]:text-[clamp(64px,_7vw,_108px)] max-sm:text-6xl max-sm:[&:lang(en)]:text-6xl"}>{query.categoryId ? title : t.typeIndex}</h1>
        <p className={"text-xs leading-loose max-w-[260px] mt-5 text-muted-foreground max-sm:max-w-[190px] max-sm:mt-4.5"}>{t.indexDescription}</p>
      </div>
      <div className={"relative py-4 px-5 bg-highlight text-[#202719] [transform:rotate(-4deg)] [&_strong]:block [&_strong]:font-mono [&_strong]:text-7xl [&_strong]:font-medium [&_strong]:leading-none [&_strong]:tracking-[-.08em] [&_span]:block [&_span]:mt-4 [&_span]:text-xs [&_span]:tracking-[.14em] max-lg:[&_strong]:text-6xl max-sm:absolute max-sm:right-0 max-sm:bottom-8 max-sm:py-3 max-sm:px-2.5 max-sm:w-22.5 max-sm:[&_strong]:text-4xl max-sm:[&_span]:mt-2.5 max-sm:[&_span]:tracking-[0]"}><strong>{posts.totalCount}</strong><span>{t.indexCountLabel}</span></div>
    </header>
    <div className={"flex justify-between items-center gap-4 [border-top:3px_solid_var(--foreground)] [border-bottom:1px_solid_var(--foreground)] py-3 max-sm:gap-2.5"}>
      <BlogDirectory {...props} />
      <BlogBreadcrumb path={path} />
    </div>
    <ControlPanel />
    <BlogFilters title={title} />
    <BlogResults posts={posts}>
      <Posts posts={posts} />
    </BlogResults>
  </div></div>
}
const collections = { grid: IndexExpandedPosts, list: IndexCompactPosts } satisfies Record<"grid" | "list", ComponentType<BlogCollectionProps>>
