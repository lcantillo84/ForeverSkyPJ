import { PostMaker } from '../../components/PostMaker'

export function PictureMakerPage() {
  return (
    <div className="flex max-w-xl flex-col gap-5">
      <header className="flex flex-col gap-1.5">
        <span className="text-xs font-semibold tracking-wider text-brand-gold uppercase">Pictures with text</span>
        <h1 className="text-3xl font-bold text-brand-ink">Picture maker</h1>
        <p className="m-0 text-[15px] text-stone-600">Make a picture for Stories or anything else, then download it. To put a picture on a post, open the post and press “Make a picture with text”.</p>
      </header>
      <section aria-label="Picture maker" className="rounded-[14px] border border-line bg-white p-4">
        <PostMaker />
      </section>
    </div>
  )
}
