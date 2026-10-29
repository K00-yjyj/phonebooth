import { Link } from 'react-router-dom';
import { Field } from '../components/ui/Field';
import { useAuth } from '../lib/authContext';
import { AuthPage } from './AuthPage';

export function Signup() {
  const { signup } = useAuth();

  return (
    <AuthPage
      title="회원가입"
      submitLabel="가입하기"
      footer={
        <>
          이미 계정이 있으신가요?{' '}
          <Link to="/login" className="text-ember-light hover:underline">
            로그인
          </Link>
        </>
      }
      onSubmit={(form) =>
        signup({
          email: String(form.get('email')),
          nickname: String(form.get('nickname')),
          password: String(form.get('password')),
        })
      }
    >
      <Field id="email" name="email" type="email" label="이메일" autoComplete="email" required />
      <Field
        id="nickname"
        name="nickname"
        label="닉네임"
        autoComplete="nickname"
        minLength={2}
        maxLength={12}
        required
      />
      <Field
        id="password"
        name="password"
        type="password"
        label="비밀번호"
        autoComplete="new-password"
        minLength={8}
        required
      />
    </AuthPage>
  );
}
