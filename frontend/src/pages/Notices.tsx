import { Link } from 'react-router-dom';
import { NoticeBoard } from '../components/NoticeBoard';
import { Page } from '../components/ui/Page';
import { buttonClass } from '../components/ui/buttonClass';
import { useAuth } from '../lib/authContext';

export function Notices() {
  const { user } = useAuth();
  return (
    <Page title="공지사항" lead="공지사항과 업데이트, 이벤트 소식을 확인하세요.">
      {user?.admin && (
        <div className="mx-auto flex max-w-7xl justify-end px-4 pb-4 sm:px-6">
          <Link to="/notices/write" className={buttonClass('primary', 'px-4 py-2 text-sm')}>
            <span className="nudge-r">공지 작성</span>
          </Link>
        </div>
      )}
      <NoticeBoard />
    </Page>
  );
}
