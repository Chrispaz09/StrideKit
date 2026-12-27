import { AuthForm } from './features/auth/AuthForm'
import { useAuth } from './features/auth/useAuth'
import { ShoesPage } from './features/shoes/ShoesPage'

export default function App() {
  const { session, rechecking, warning, retry, logout, expire } = useAuth()
  const signedIn = session.status === 'authenticated'
  return (
    <>
      {rechecking && <p role="status" className="m-8">Checking your session…</p>}
      <header hidden={rechecking} className="flex min-h-15 flex-wrap items-center gap-x-4 gap-y-2 border-b border-line px-[5%] py-2 desktop:min-h-20 desktop:gap-10">
        <div className="flex items-center gap-2 text-[22px] font-black tracking-tight uppercase italic desktop:text-[26px]">
          <img src="/stridekit.svg" width="41" height="34" alt="" />
          StrideKit
        </div>
        {signedIn && <>
          <a href="#rotation" aria-current="page" className="border-b-3 border-lime py-2 text-sm font-bold text-lime">
            My shoes
          </a>
          <div className="ml-auto flex min-w-0 items-center gap-4 text-sm">
            <span className="truncate text-muted" title={session.user.username}>{session.user.username}</span>
            <button className="shrink-0 rounded-card border border-line px-4 py-2 font-bold hover:border-lime focus-visible:outline-lime"
              onClick={logout}>Log out</button>
          </div>
        </>}
      </header>
      <main hidden={rechecking} id={signedIn ? 'rotation' : undefined} className="mx-[5%] my-8">
        {warning && <p role="alert" className="mb-4 text-red-300">{warning}</p>}
        {signedIn && <>
          <h1 className="text-[42px] leading-tight font-black tracking-tight uppercase desktop:text-6xl">My shoes</h1>
          <ShoesPage key={session.generation} onExpired={expire} />
        </>}
        {session.status === 'anonymous' && <AuthForm message={session.message} />}
        {session.status === 'checking' && <p role="status">Checking your session…</p>}
        {session.status === 'loggingOut' && <p role="status">Logging out…</p>}
        {session.status === 'failed' && <div role="alert">
          <p>{session.message}</p>
          <button className="mt-4 font-bold text-lime underline" onClick={retry}>Retry</button>
        </div>}
      </main>
    </>
  )
}
