"use client"
import { useI18n } from "@/components/app-providers"
import { ArrowUpRight } from "lucide-react"
import Link from "next/link"
import { Brand, useEntries } from "../home-brand"
import { SidebarTools } from "./sidebar-tools"
export function NumberedNavigation() {
  const { t } = useI18n()
  const entries = useEntries()
  return <header data-home-navigation="numbered" className="flex flex-wrap items-center justify-between gap-x-2 gap-y-6 px-4 pt-7 sm:gap-x-6 sm:px-0 xl:sticky xl:top-0 xl:h-dvh xl:flex-col xl:flex-nowrap xl:items-stretch xl:justify-start xl:gap-0 xl:self-start xl:overflow-y-auto xl:border-r xl:border-border xl:pt-13 xl:pr-7 xl:pb-6 xl:[@media(max-height:46.25rem)]:pt-6">
    <Brand />
    <nav aria-label={t.siteNavigation} className="order-3 w-full xl:order-none xl:mt-16 xl:shrink-0 xl:[@media(max-height:46.25rem)]:mt-6">
      <p className="mb-4 hidden justify-between text-xs tracking-[.2em] text-muted-foreground xl:flex">{t.index}<span aria-hidden="true">↙</span></p>
      <ul className="grid grid-cols-2 gap-x-6 sm:grid-cols-4 xl:block">
        {entries.map((entry, index) => <li key={entry.href} className={index === 0 ? "hidden xl:block" : undefined}>
          <Link href={entry.href} aria-current={index === 0 ? "page" : undefined} className="group flex min-h-14 items-center gap-3 border-t border-border py-3 hover:text-primary xl:min-h-15.5 aria-[current=page]:text-primary">
            <span className="mt-1 self-start font-mono text-xs text-muted-foreground" aria-hidden="true">{String(index).padStart(2, "0")}</span>
            <span className="min-w-0"><span className="font-heading text-lg wrap-anywhere xl:text-base">{entry.label}</span><span className="mt-1.5 hidden font-mono text-xs tracking-[.12em] text-muted-foreground xl:block" aria-hidden="true">{entry.caption}</span></span>
            <ArrowUpRight aria-hidden="true" className="ml-auto size-4 shrink-0 text-muted-foreground max-xs:hidden" />
          </Link>
        </li>)}
      </ul>
    </nav>
    <SidebarTools />
  </header>
}
