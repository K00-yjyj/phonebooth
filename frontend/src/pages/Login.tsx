import { Link, useLocation } from 'react-router-dom';
import { Field } from '../components/ui/Field';
import { useAuth } from '../lib/authContext';
import { AuthPage } from './AuthPage';

export function Login() {
  const { login } = useAuth();
  // 회원가입으로 넘어가도 돌아갈 주소(state.from)를 잃지 않게 그대로 넘긴다.
  const { state } = useLocation();

  return (
    <AuthPage
      title="로그인"
      submitLabel="로그인"
      footer={
        <>
          계정이 없으신가요?{' '}
          <Link to="/signup" state={state} className="text-ember-light hover:underline">
            회원가입
          </Link>
        </>
      }
      onSubmit={(form) =>
        login({ email: String(form.get('email')), password: String(form.get('password')) })
      }
    >
      <Field id="email" name="email" type="email" label="이메일" autoComplete="email" required />
      <Field
        id="password"
        name="password"
        type="password"
        label="비밀번호"
        autoComplete="current-password"
        required
      />
    </AuthPage>
  );
}
