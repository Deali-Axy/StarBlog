import type { ReactNode } from "react"
export function SidebarFrame({ navigation, footer, children }: {
  navigation: ReactNode
  footer: ReactNode
  children: ReactNode
}) { return <div className="mx-auto w-full max-w-[calc(var(--home-width)+3rem)] px-2 xl:grid xl:grid-cols-[12rem_minmax(0,1fr)] xl:gap-10 xl:max-w-[calc(var(--home-width)+24rem)] xl:px-8 2xl:gap-14 2xl:px-12">{navigation}<div className="min-w-0 xl:[container-type:inline-size]"><main id="home-content" tabIndex={-1}>{children}</main>{footer}</div></div> }
