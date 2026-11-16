import type { FormEvent } from 'react';
import { Link, useLocation } from 'react-router-dom';
import { Field } from '../components/ui/Field';
import { useAuth } from '../lib/authContext';
import { AuthPage } from './AuthPage';

const MISMATCH = '비밀번호가 일치하지 않습니다.';

// 입력할 때마다 확인 칸에 브라우저 기본 검증 메시지를 걸어, 다르면 제출 자체가 막히게 한다.
function syncConfirm(event: FormEvent<HTMLInputElement>) {
  const form = event.currentTarget.form;
  const password = form?.elements.namedItem('password') as HTMLInputElement | null;
  const confirm = form?.elements.namedItem('passwordConfirm') as HTMLInputElement | null;
  if (!password || !confirm) return;
  confirm.setCustomValidity(confirm.value && confirm.value !== password.value ? MISMATCH : '');
}

export function Signup() {
  const { signup } = useAuth();
  const { state } = useLocation();

  return (
    <AuthPage
      title="회원가입"
      submitLabel="가입하기"
      footer={
        <>
          이미 계정이 있으신가요?{' '}
          <Link to="/login" state={state} className="text-ember-light hover:underline">
            로그인
          </Link>
        </>
      }
      onSubmit={async (form) => {
        // 확인 값은 서버로 보내지 않는다. 다르면 요청 없이 멈춘다.
        if (form.get('password') !== form.get('passwordConfirm')) {
          throw new Error(MISMATCH);
        }
        await signup({
          email: String(form.get('email')),
          nickname: String(form.get('nickname')),
          password: String(form.get('password')),
        });
      }}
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
        onInput={syncConfirm}
      />
      <Field
        id="passwordConfirm"
        name="passwordConfirm"
        type="password"
        label="비밀번호 확인"
        autoComplete="new-password"
        required
        onInput={syncConfirm}
      />
    </AuthPage>
  );
}
