import { Link } from 'react-router-dom';
import { Page } from '../components/ui/Page';
import { buttonClass } from '../components/ui/buttonClass';

export function NotFound() {
  return (
    <Page title="페이지를 찾을 수 없습니다.">
      <div className="mx-auto max-w-7xl px-4 pb-20 sm:px-6">
        <Link to="/" className={buttonClass('secondary')}>
          메인으로 돌아가기
        </Link>
      </div>
    </Page>
  );
}
