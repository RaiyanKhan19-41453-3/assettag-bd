import { Link } from 'react-router-dom'
import { ArrowLeft, ScanLine } from 'lucide-react'

interface LegalSection {
  title: string
  body: string
}

interface LegalPageLayoutProps {
  title: string
  intro: string
  sections: LegalSection[]
  backLabel: string
}

const YEAR = new Date().getFullYear()

/** Shared, public-facing shell for the privacy and terms pages. */
export function LegalPageLayout({ title, intro, sections, backLabel }: LegalPageLayoutProps) {
  return (
    <div className="min-h-screen bg-slate-50 dark:bg-slate-950">
      <header className="border-b border-slate-200 bg-white dark:border-slate-700 dark:bg-slate-900">
        <div className="mx-auto flex max-w-3xl items-center gap-2.5 px-4 py-4 sm:px-6">
          <div className="flex h-9 w-9 items-center justify-center rounded-lg bg-brand-600 text-white">
            <ScanLine className="h-5 w-5" />
          </div>
          <span className="text-sm font-bold text-slate-900 dark:text-slate-100">AssetTag BD</span>
          <Link to="/login" className="ml-auto text-xs font-semibold text-brand-600 hover:underline dark:text-brand-300">
            <ArrowLeft className="mr-1 inline h-3.5 w-3.5" />
            {backLabel}
          </Link>
        </div>
      </header>

      <main className="mx-auto max-w-3xl px-4 py-10 sm:px-6">
        <h1 className="text-3xl font-bold text-slate-900 dark:text-slate-100">{title}</h1>
        <p className="mt-3 text-sm leading-relaxed text-slate-600 dark:text-slate-300">{intro}</p>

        <div className="mt-8 space-y-6">
          {sections.map((section) => (
            <section key={section.title} className="card p-5 sm:p-6">
              <h2 className="text-base font-semibold text-slate-900 dark:text-slate-100">{section.title}</h2>
              <p className="mt-2 text-sm leading-relaxed text-slate-600 dark:text-slate-300">{section.body}</p>
            </section>
          ))}
        </div>

        <p className="mt-8 border-t border-slate-200 pt-6 text-xs text-slate-500 dark:border-slate-700 dark:text-slate-400">
          © {YEAR} AssetTag BD · <Link to="/privacy" className="hover:underline">Privacy</Link> · <Link to="/terms" className="hover:underline">Terms</Link>
        </p>
      </main>
    </div>
  )
}
