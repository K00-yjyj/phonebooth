import { Link } from 'react-router-dom';
import { formatDate, noticeLabel, type Notice } from '../lib/site';

export function NoticeList({ items }: { items: Notice[] }) {
  return (
    <ul className="divide-y divide-white/5">
      {items.map((notice) => (
        <li key={notice.id}>
          <Link
            to={`/notices/${notice.id}`}
            className="group flex items-baseline gap-3 py-4 sm:items-center sm:gap-5"
          >
            <span className="text-ember-light w-14 shrink-0 text-xs">
              {noticeLabel(notice.type)}
            </span>
            <span className="min-w-0 flex-1">
              <span className="group-hover:text-ember-light block truncate text-sm transition">
                {notice.title}
              </span>
              {/* 모바일은 날짜를 제목 아래로 내려 제목 자리를 넓힌다. */}
              <time dateTime={notice.publishedAt} className="text-fog mt-1 block text-xs sm:hidden">
                {formatDate(notice.publishedAt)}
              </time>
            </span>
            <time
              dateTime={notice.publishedAt}
              className="text-fog hidden shrink-0 text-xs sm:block"
            >
              {formatDate(notice.publishedAt)}
            </time>
          </Link>
        </li>
      ))}
    </ul>
  );
}
