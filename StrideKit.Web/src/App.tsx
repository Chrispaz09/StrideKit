import { ShoesPage } from './features/shoes/ShoesPage'

export default function App() {
  return (
    <>
      <header className="flex h-15 items-center gap-7 border-b border-line px-[5%] desktop:h-20 desktop:gap-15">
        <div className="flex items-center gap-2 text-[22px] font-black tracking-tight uppercase italic desktop:text-[26px]">
          <img src="/stridekit.svg" width="41" height="34" alt="" />
          StrideKit
        </div>
        <a href="#rotation" aria-current="page" className="grid h-full items-center border-b-3 border-lime text-sm font-bold text-lime">
          My shoes
        </a>
      </header>
      <main id="rotation" className="mx-[5%] my-8">
        <h1 className="text-[42px] leading-tight font-black tracking-tight uppercase desktop:text-6xl">My shoes</h1>
        <ShoesPage />
      </main>
    </>
  )
}
