using System.Text.RegularExpressions;

namespace DeepColony.Core
{
    /// <summary>가입과 로그인 입력 규칙. 틀리면 이유를, 맞으면 null을 돌려준다.</summary>
    public static class AccountRules
    {
        public static string CheckEmail(string email) =>
            Regex.IsMatch(email, @"^[^@\s]+@[^@\s.]+(\.[^@\s.]+)+\z") ? null : "이메일은 '이름@도메인.끝' 꼴이어야 합니다";

        public static string CheckPassword(string password) =>
            password.Length >= 6 && password.Length <= 30 ? null : "비밀번호는 6~30자여야 합니다";

        // supabase/migrations의 profiles.nickname 검사와 같아야 한다
        public static string CheckNickname(string nickname) =>
            Regex.IsMatch(nickname, @"^[가-힣A-Za-z0-9_]{2,12}\z") ? null : "닉네임은 한글, 영문, 숫자, 밑줄로 2~12자여야 합니다";
    }
}
