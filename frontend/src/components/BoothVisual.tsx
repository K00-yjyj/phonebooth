import { useRef, useState, type PointerEvent } from 'react';

// 게임 표지의 전화부스(PhoneboothMenuCutout)를 살아 있게 만든다.
// 마우스를 따라 살짝 기울고, 간판 조명이 꺼질 듯 깜빡이며, 올리면 전화가 울리듯 붉은 파장이 퍼진다.
export function BoothVisual({ className = '' }: { className?: string }) {
  const frame = useRef<HTMLDivElement>(null);
  const [tilt, setTilt] = useState({ x: 0, y: 0 });

  const onMove = (event: PointerEvent<HTMLDivElement>) => {
    const rect = frame.current?.getBoundingClientRect();
    if (!rect) {
      return;
    }
    const px = (event.clientX - rect.left) / rect.width - 0.5;
    const py = (event.clientY - rect.top) / rect.height - 0.5;
    setTilt({ x: py * -8, y: px * 12 });
  };

  return (
    <div
      ref={frame}
      className={`group relative aspect-[960/905] w-full [perspective:1200px] ${className}`}
      onPointerMove={onMove}
      onPointerLeave={() => setTilt({ x: 0, y: 0 })}
    >
      {/* 바닥의 붉은 빛 웅덩이 */}
      <div
        className="bg-ember/40 group-hover:bg-ember-light/50 absolute inset-x-[15%] bottom-[2%] h-[12%] rounded-[100%] blur-2xl transition duration-700"
        aria-hidden="true"
      />

      <div
        className="relative size-full transition-transform duration-300 ease-out motion-reduce:transition-none"
        style={{ transform: `rotateX(${tilt.x}deg) rotateY(${tilt.y}deg)` }}
      >
        <img
          src="/media/title-booth.webp"
          alt="녹슨 붉은 전화부스. 문이 열려 있고 안에 수화기가 걸려 있다."
          className="size-full object-contain drop-shadow-[0_30px_40px_rgba(0,0,0,0.8)]"
          fetchPriority="high"
        />

        {/* PHONE 간판 조명: 꺼질 듯 깜빡인다. 위치는 이미지 비율 기준. */}
        <div
          className="animate-flicker absolute top-[3%] left-[38%] h-[9%] w-[34%] rounded-md bg-amber-100/35 mix-blend-screen blur-md"
          aria-hidden="true"
        />
        {/* 부스 안 천장등 */}
        <div
          className="absolute top-[18%] left-[42%] h-[6%] w-[22%] rounded-full bg-amber-50/25 mix-blend-screen blur-lg"
          aria-hidden="true"
        />

        {/* 전화기에서 퍼지는 붉은 파장: 올리면 울린다 */}
        <div
          className="absolute top-[41%] left-[41%] size-[14%] opacity-0 transition-opacity duration-300 group-hover:opacity-100"
          aria-hidden="true"
        >
          <span className="animate-ripple border-ember-light/80 absolute inset-0 rounded-full border-2" />
          <span className="animate-ripple border-ember-light/80 absolute inset-0 rounded-full border-2 [animation-delay:0.9s]" />
          <span className="animate-ripple border-ember-light/80 absolute inset-0 rounded-full border-2 [animation-delay:1.8s]" />
        </div>
      </div>
    </div>
  );
}
