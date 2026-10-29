import { useState } from 'react';
import { useApi } from '../hooks/useApi';
import { api } from '../lib/api';
import { EmptyState } from './ui/EmptyState';
import { Section } from './ui/Section';

// 백엔드 계약: GET /api/notices?type=notice|update|event → Notice[]
export type NoticeType = 'notice' | 'update' | 'event';
export type Notice = { id: number; type: NoticeType; title: string; publishedAt: string };

const tabs: { type: NoticeType; label: string }[] = [
  { type: 'notice', label: '공지사항' },
  { type: 'update', label: '업데이트' },
  { type: 'event', label: '이벤트' },
];

export function NoticeBoard() {
  const [type, setType] = useState<NoticeType>('notice');
  const state = useApi(() => api.get<Notice[]>(`/notices?type=${type}`), [type]);

  return (
    <Section
      id="notices"
      eyebrow="소식"
      title="공지사항 · 업데이트 · 이벤트"
      className="bg-surface/50"
    >
      <div role="tablist" className="mt-8 flex gap-2 border-b border-white/10">
        {tabs.map((tab) => (
          <button
            key={tab.type}
            role="tab"
            type="button"
            aria-selected={type === tab.type}
            onClick={() => setType(tab.type)}
            className={`-mb-px border-b-2 px-4 py-3 text-sm font-semibold transition ${
              type === tab.type
                ? 'border-ember text-bone'
                : 'text-fog hover:text-bone border-transparent'
            }`}
          >
            {tab.label}
          </button>
        ))}
      </div>

      <div className="mt-2 min-h-48">
        {state.status === 'loading' && <p className="text-fog py-10 text-sm">불러오는 중…</p>}
        {state.status === 'error' && (
          <EmptyState
            title={
              state.error.isNotImplemented
                ? '아직 등록된 소식이 없습니다.'
                : '소식을 불러오지 못했습니다.'
            }
            detail={state.error.isNotImplemented ? undefined : state.error.message}
          />
        )}
        {state.status === 'ready' &&
          (state.data.length === 0 ? (
            <EmptyState title="아직 등록된 소식이 없습니다." />
          ) : (
            <ul className="divide-y divide-white/5">
              {state.data.map((notice) => (
                <li key={notice.id} className="flex items-center justify-between gap-4 py-4">
                  <span className="truncate">{notice.title}</span>
                  <time dateTime={notice.publishedAt} className="text-fog shrink-0 text-xs">
                    {new Date(notice.publishedAt).toLocaleDateString('ko-KR')}
                  </time>
                </li>
              ))}
            </ul>
          ))}
      </div>
    </Section>
  );
}
