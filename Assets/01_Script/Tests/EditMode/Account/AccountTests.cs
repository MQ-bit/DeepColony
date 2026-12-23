using DeepColony.Core;
using DeepColony.Game;
using NUnit.Framework;

public class AccountTests
{
    [TestCase("a@b.co", true)]
    [TestCase("a@b", false)]
    [TestCase("a b@c.com", false)]
    [TestCase("a@b..com", false)]
    [TestCase("", false)]
    public void Email(string value, bool ok) => Assert.AreEqual(ok, AccountRules.CheckEmail(value) == null);

    [TestCase("123456", true)]
    [TestCase("12345", false)]
    [TestCase("123456789012345678901234567890", true)]
    [TestCase("1234567890123456789012345678901", false)]
    public void Password(string value, bool ok) => Assert.AreEqual(ok, AccountRules.CheckPassword(value) == null);

    [TestCase("개척자_1", true)]
    [TestCase("a", false)]
    [TestCase("abcdefghijklm", false)]
    [TestCase("개척 자", false)]
    [TestCase("ab\n", false)]
    public void Nickname(string value, bool ok) => Assert.AreEqual(ok, AccountRules.CheckNickname(value) == null);

    [Test]
    public void ReadsServerErrors()
    {
        StringAssert.Contains("연결", Account.ReadError(0, null));
        StringAssert.Contains("맞지 않습니다", Account.ReadError(400, "{\"code\":400,\"error_code\":\"invalid_credentials\"}"));
        StringAssert.Contains("이미 가입", Account.ReadError(422, "{\"error_code\":\"user_already_exists\"}"));
        StringAssert.Contains("서버가", Account.ReadError(502, "<html>Bad Gateway</html>"));
        StringAssert.Contains("서버가", Account.ReadError(500, ""));
    }
}
