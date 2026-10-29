import { Link } from 'react-router-dom';
import { formatDate, noticeLabel, type Notice } from '../lib/site';

export function NoticeList({ items }: { items: Notice[] }) {
  return (
    <ul className="divide-y divide-white/5">
      {items.map((notice) => (
        <li key={notice.id}>
          <Link
            to={`/notices/${notice.id}`}
            className="group flex items-center gap-3 py-4 sm:gap-5"
          >
            <span className="text-ember-light w-14 shrink-0 text-xs">
              {noticeLabel(notice.type)}
            </span>
            <span className="group-hover:text-ember-light min-w-0 flex-1 truncate text-sm transition">
              {notice.title}
            </span>
            <time dateTime={notice.publishedAt} className="text-fog shrink-0 text-xs">
              {formatDate(notice.publishedAt)}
            </time>
          </Link>
        </li>
      ))}
    </ul>
  );
}
