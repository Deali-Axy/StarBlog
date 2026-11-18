"use client"
import { useI18n } from "@/components/app-providers"
import { site } from "@/lib/site"
import { FolioBackToTop, FolioCopyright, FolioFooterNav, FolioFooterWordmark, FolioHeaderTools, FolioHeaderWordmark, FolioSiteNav } from "./views/folio-chrome-parts"
export function FolioHeader() {
  const { t } = useI18n()
  return <header data-blog-header="editorial" className={"sticky top-0 z-40 bg-background text-foreground"}>
    <div className={"w-[min(100%_-_96px,_1200px)] mx-auto max-lg:w-[calc(100%_-_48px)] max-sm:w-[calc(100%_-_32px)]"}>
      <div className={"grid grid-cols-[1fr_auto_1fr] gap-6 items-center min-h-19 max-sm:flex max-sm:min-h-16.5 max-sm:gap-2 max-sm:justify-between"}>
        <p className={"text-xs leading-loose text-muted-foreground [&_span]:block [&_span]:font-mono [&_span]:text-xs [&_span]:font-normal [&_span]:leading-normal [&_span]:tracking-[.1em] [&_span]:mt-1 max-sm:hidden"}>{site.authorName}<span>{t.folioChromeLabel}</span></p>
        <FolioHeaderWordmark />
        <FolioHeaderTools />
      </div>
      <FolioSiteNav />
    </div>
  </header>
}
export function FolioFooter() {
  const { t } = useI18n()
  return <footer data-blog-footer="editorial" className={"pbs-8 pbe-6 max-sm:py-5"}>
    <div className={"w-[min(100%_-_96px,_1200px)] mx-auto border-t border-border/60 text-center pt-10 max-lg:w-[calc(100%_-_48px)] max-sm:w-[calc(100%_-_32px)] max-sm:pt-7"}>
      <span className={"inline-block text-primary text-3xl"} aria-hidden="true">✳</span>
      <p className={"mt-4 font-heading text-[clamp(2.375rem,_4.5vw,_4.125rem)] font-semibold leading-snug tracking-[-.04em] max-sm:text-4xl"}>{t.folioFooterHeadline}</p>
      <p className={"mt-3 text-xs text-muted-foreground max-sm:leading-loose"}>{t.folioFooterNote}</p>
      <FolioFooterNav />
      <div className={"flex flex-wrap items-center justify-between gap-5 pt-5 text-xs text-muted-foreground max-sm:gap-4 max-sm:justify-center"}><FolioFooterWordmark /><FolioCopyright /><FolioBackToTop /></div>
    </div>
  </footer>
}
