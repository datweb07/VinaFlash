import Image from "next/image";
import { cn } from "@/lib/utils";

/**
 * Ảnh chụp thật của app trong khung điện thoại. `cut` thì khung bị cắt ở đáy, chỉ thấy phần trên của màn hình.
 * `lift` kéo ảnh lên để bỏ khoảng trống ở đầu màn hình.
 */
export function Phone({ shot, alt, cut, lift, priority, className }: { shot: string; alt: string; cut?: boolean; lift?: boolean; priority?: boolean; className?: string }) {
  return (
    <div className={cn("overflow-hidden", cut && "aspect-[4/5]", className)}>
      <div className="overflow-hidden rounded-[2.6rem] border-[10px] border-[#26343b] bg-[#131f24] shadow-[inset_0_0_0_2px_#37464f]">
        <Image src={`/app/${shot}.webp`} alt={alt} width={736} height={1472} priority={priority} sizes="(min-width: 768px) 300px, 260px" className={cn("h-auto w-full", lift && "-mt-[28%]")} />
      </div>
    </div>
  );
}
