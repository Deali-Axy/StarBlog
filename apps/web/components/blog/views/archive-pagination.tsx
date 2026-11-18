"use client"
import { useI18n } from "@/components/app-providers"
import { BlogLink, useBlogNavigation } from "@/components/blog/blog-navigation"
import { Button } from "@/components/ui/button"
import { Pagination } from "@/components/ui/pagination"
import { cn } from "@/lib/utils"
import { ChevronLeft, ChevronRight } from "lucide-react"
import { pageNumbers } from "../pagination-model"
export function ArchivePaginationNav({ totalPages, totalCount, itemCount }: {
  totalPages: number
  totalCount: number
  itemCount: number
}) {
  const { t } = useI18n()
  const { query, href } = useBlogNavigation()
  const { page, pageSize } = query
  const start = itemCount ? (page - 1) * pageSize + 1 : 0
  if(totalPages < 1 || page > totalPages)
    return null
  return (<Pagination aria-label={t.articlePagination} className="m-0 flex flex-wrap items-center justify-between gap-2.5 border-t border-border bg-background px-[14px] py-[12px] font-mono max-[63.9375rem]:p-5 max-[39.9375rem]:px-[10px] max-[39.9375rem]:py-[16px]">
    <div className="flex flex-wrap items-center gap-2">
      <p className="text-[.5625rem] text-muted-foreground">{t.resultRange(start, start + Math.max(0, itemCount - 1), totalCount)}</p>
      <div className="flex items-center gap-1 text-xs text-muted-foreground">
        <span className="mr-1">{t.perPage}</span>
        {[6, 12, 24].map((size) => <BlogLink key={size} href={href({ pageSize: size })} aria-label={`${t.perPage} ${size}`} aria-current={pageSize === size ? "true" : undefined} className={cn("flex h-8 min-w-8 items-center justify-center rounded-md px-1.5", pageSize === size ? "bg-accent font-medium text-primary" : "hover:bg-muted")}>{size}</BlogLink>)}
      </div>
    </div>
    <div className="flex max-w-full flex-wrap items-center gap-0">
      {page > 1 ? <Button variant="outline" size="icon" asChild><BlogLink href={href({ page: page - 1 })} aria-label={t.previousPage}><ChevronLeft /></BlogLink></Button>
        : <Button variant="outline" size="icon" disabled aria-label={t.previousPage}><ChevronLeft /></Button>}
      {pageNumbers(page, totalPages).map((number) => typeof number === "string" ? <span key={number} className="px-1 text-muted-foreground" aria-hidden="true">…</span>
        : <BlogLink key={number} href={href({ page: number })} aria-label={t.pageOf(number, totalPages)} aria-current={page === number ? "page" : undefined} className={cn("flex size-9 items-center justify-center rounded-lg text-sm tabular-nums", page === number ? "bg-primary font-medium text-primary-foreground" : "text-muted-foreground hover:bg-muted")}>{number}</BlogLink>)}
      {page < totalPages ? <Button variant="outline" size="icon" asChild><BlogLink href={href({ page: page + 1 })} aria-label={t.nextPage}><ChevronRight /></BlogLink></Button>
        : <Button variant="outline" size="icon" disabled aria-label={t.nextPage}><ChevronRight /></Button>}
    </div>
  </Pagination>)
}
