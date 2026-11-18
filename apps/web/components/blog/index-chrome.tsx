"use client"
import { useI18n } from "@/components/app-providers"
import { routes } from "@/lib/routes"
import { ArrowUpRight } from "lucide-react"
import { IndexBackToTop, IndexCopyright, IndexFooterNav, IndexFooterWordmark, IndexHeaderTools, IndexHeaderWordmark, IndexSiteNav } from "./views/index-chrome-parts"
export function IndexHeader() {
  const { t } = useI18n()
  return <header data-blog-header="library" className={"sticky top-0 z-40 bg-background text-foreground"}>
    <div className={"flex items-center gap-8 min-h-20 w-[min(100%_-_64px,_1280px)] mx-auto [border-bottom:2px_solid_var(--foreground)] max-xl:gap-5 max-lg:w-[calc(100%_-_48px)] max-sm:w-[calc(100%_-_32px)] max-sm:min-h-18 max-sm:gap-2 max-xs:flex-wrap max-xs:py-3"}>
      <div className={"flex flex-col items-start gap-2 shrink-0 [&_>_span]:ml-8 [&_>_span]:text-xs [&_>_span]:tracking-[.18em] max-sm:gap-1.5 max-sm:[&_>_span]:ml-6.5 max-sm:[&_>_span]:tracking-[.1em]"}><IndexHeaderWordmark /><span>{t.indexChromeLabel}</span></div>
      <IndexSiteNav />
      <IndexHeaderTools />
    </div>
  </header>
}
export function IndexFooter() {
  const { t } = useI18n()
  return <footer data-blog-footer="library" className={"[--footer-foreground:#eff1e7] mt-6 [background:#1b2018] text-footer-foreground [&_:is(a,_button):focus-visible]:outline-current"}>
    <div className={"grid grid-cols-[minmax(0,_1fr)_220px] gap-12 w-[min(100%_-_64px,_1280px)] mx-auto pbs-14 pbe-6 max-sm:w-[calc(100%_-_32px)] max-sm:grid-cols-[minmax(0,_1fr)] max-sm:gap-8 max-sm:pt-9"}>
      <div className={"[&_p]:text-[clamp(48px,_6vw,_84px)] [&_p]:leading-tight [&_p]:tracking-[-.055em] [&_p]:font-bold [&_p]:wrap-anywhere [&_>_a]:inline-flex [&_>_a]:items-center [&_>_a]:justify-between [&_>_a]:gap-18 [&_>_a]:mt-7 [&_>_a]:py-3.5 [&_>_a]:px-4.5 [&_>_a]:bg-highlight [&_>_a]:text-[#202719] [&_>_a]:text-xs max-sm:[&_p]:text-5xl max-sm:[&_>_a]:mt-5 max-sm:[&_>_a]:py-3"}><p>{t.indexFooterHeadline}</p><a href={routes.feed}>{t.subscribe}<ArrowUpRight className="size-6" aria-hidden="true" /></a></div>
      <IndexFooterNav />
      <div className={"col-[1_/_-1] flex flex-wrap items-center gap-6 [border-top:1px_solid_color-mix(in_srgb,_var(--footer-foreground)_25%,_transparent)] pt-6 font-mono text-xs font-normal leading-normal max-sm:gap-y-3 max-sm:gap-x-5"}><IndexFooterWordmark /><IndexCopyright /><IndexBackToTop /></div>
    </div>
  </footer>
}
