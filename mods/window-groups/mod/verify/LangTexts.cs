namespace ProbablyStolenWindowGroups.Verify
{
    /// <summary>測試裡的語言（假 Loc 的 Use 收的名字）：2.3.0 以前 Strings 的 Lang 列舉只有這三種，原本的測試照用。</summary>
    static class Lang
    {
        public const string En = "en", ZhHans = "zh", ZhHant = "zh-Hant";
    }

    /// <summary>
    /// 某個語言的 Strings：2.4.0 起 Strings 是靜態的、照目前的語言從 Loc 取字，這個轉接讓原本「Strings.For(Lang.En).Saved(…)」的測試照寫，
    /// 每次取字前先把假 Loc（FakeLoc.cs）切到這個語言。
    /// </summary>
    sealed class LangTexts
    {
        readonly string _lang;
        LangTexts(string lang) => _lang = lang;
        public static LangTexts For(string lang) => new LangTexts(lang);

        T In<T>(System.Func<T> f)
        {
            Loc.Use(_lang);
            return f();
        }

        public string Saved(int group, int count, string name = null) => In(() => Strings.Saved(group, count, name));
        public string Cleared(int group, string name = null) => In(() => Strings.Cleared(group, name));
        public string Empty(int group, string name = null) => In(() => Strings.Empty(group, name));
        public string Skipped(int group, int missing, int locked, string name = null) => In(() => Strings.Skipped(group, missing, locked, name));
        public string ConfigLabel(int group, bool save) => In(() => Strings.ConfigLabel(group, save));
        public string ConfigTip(int group, bool save) => In(() => Strings.ConfigTip(group, save));
        public string CloseOthersLabel => In(() => Strings.CloseOthersLabel);
        public string CloseOthersTip => In(() => Strings.CloseOthersTip);
        public string RepeatLabel => In(() => Strings.RepeatLabel);
        public string RepeatTip => In(() => Strings.RepeatTip);
        public string CloseLockedLabel => In(() => Strings.CloseLockedLabel);
        public string CloseLockedTip => In(() => Strings.CloseLockedTip);
        public string TabsLabel => In(() => Strings.TabsLabel);
        public string TabsTip => In(() => Strings.TabsTip);
        public string ListLabel => In(() => Strings.ListLabel);
        public string ListTip => In(() => Strings.ListTip);
        public string ListAgainLabel => In(() => Strings.ListAgainLabel);
        public string ListAgainTip => In(() => Strings.ListAgainTip);
        public string ListTitle => In(() => Strings.ListTitle);
        public string ListEmpty => In(() => Strings.ListEmpty);
        public string DisplayName(int group, string name) => In(() => Strings.DisplayName(group, name));
        public string WindowCount(int count) => In(() => Strings.WindowCount(count));
        public string Rename => In(() => Strings.Rename);
        public string RenameOk => In(() => Strings.RenameOk);
        public string Delete => In(() => Strings.Delete);
        public string DeleteSure => In(() => Strings.DeleteSure);
        public string TooltipHead(string displayName, int count) => In(() => Strings.TooltipHead(displayName, count));
        public string NumberTip => In(() => Strings.NumberTip);
        public string MenuName(Rules.MenuEntry e) => In(() => Strings.MenuName(e));
    }
}
