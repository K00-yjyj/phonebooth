import { NoticeBoard } from '../components/NoticeBoard';
import { Page } from '../components/ui/Page';

export function Notices() {
  return (
    <Page title="공지사항" lead="공지사항과 업데이트, 이벤트 소식을 확인하세요.">
      <NoticeBoard />
    </Page>
  );
}
