import { controls } from '../content';
import { Section } from './ui/Section';

export function Controls() {
  return (
    <Section
      id="controls"
      eyebrow="조작"
      title="기본 키"
      lead="모든 키는 게임 안 설정에서 바꿀 수 있습니다. 화면 안내도 바꾼 키로 표시됩니다."
    >
      <div className="mt-12 grid grid-cols-1 gap-6 md:grid-cols-3">
        {controls.map((group) => (
          <div key={group.group} className="border-line bg-ink/60 rounded-lg border p-6">
            <h3 className="text-lg font-semibold">{group.group}</h3>
            <dl className="mt-4 space-y-3">
              {group.items.map((item) => (
                <div key={item.action} className="flex items-start gap-4">
                  <dt className="flex w-32 shrink-0 flex-wrap gap-1">
                    {item.keys.map((key) => (
                      <kbd
                        key={key}
                        className="border-line bg-surface text-ember-light inline-flex h-5 min-w-5 items-center justify-center rounded border px-1.5 font-mono text-xs leading-none"
                      >
                        {key}
                      </kbd>
                    ))}
                  </dt>
                  <dd className="text-fog text-sm leading-relaxed">{item.action}</dd>
                </div>
              ))}
            </dl>
          </div>
        ))}
      </div>
    </Section>
  );
}
