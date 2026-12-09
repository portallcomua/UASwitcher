namespace UASwitcher.Core;
public enum UiLanguage { Ukrainian, English }
public static class Localization
{
    public static UiLanguage Current { get; set; } = UiLanguage.Ukrainian;
    private static readonly IReadOnlyDictionary<string,(string Uk,string En)> Text = new Dictionary<string,(string,string)>
    {
        ["settings"]=("Налаштування","Settings"),["pause"]=("Пауза","Pause"),["resume"]=("Продовжити","Resume"),
        ["language"]=("Мова програми","Application language"),["exit"]=("Вихід","Exit"),
        ["main"]=("Основне","General"),["ai"]=("AI / Режими","AI / Modes"),["rules"]=("Правила","Rules"),
        ["pro_ads"]=("PRO та реклама","PRO & Advertising"),["stats"]=("Статистика","Statistics"),["diag"]=("Діагностика","Diagnostics"),
        ["startup"]=("Автозапуск","Start with Windows"),["compatibility"]=("Сумісність і затримки","Compatibility and delays"),
        ["hotkeys"]=("Гарячі клавіші","Hotkeys"),["auto_replace"]=("Автоматична заміна","Automatic correction"),
        ["local_engine"]=("Локальний рушій і словники","Local engine and dictionaries"),
        ["brain"]=("Personal Brain (SQLite)","Personal Brain (SQLite)"),
        ["cloud_pro"]=("Хмарний AI доступний у PRO за власним API-ключем","Cloud AI is available in PRO with your own API key"),
        ["key_privacy"]=("Ключ зберігається локально та не передається UAServer","The key is stored locally and is not shared with UAServer"),
        ["app_exclusions"]=("Винятки програм","Application exclusions"),["personal_rules"]=("Особисті правила та заблоковані заміни","Personal rules and blocked corrections"),
        ["ru_guard"]=("RU Guard","RU Guard"),["brain_io"]=("Імпорт / експорт бібліотеки","Import / export library"),
        ["local_stats"]=("Локальна статистика","Local statistics"),["phrase_tests"]=("Перевірка прикладів і тестування фраз","Examples and phrase testing"),
        ["local_log"]=("Журнал зберігається на цьому комп’ютері","The journal stays on this computer"),
        ["pro_title"]=("UASwitcher PRO","UASwitcher PRO"),["purchase_email"]=("Email покупки","Purchase email"),
        ["gemini_key"]=("Gemini API key (лише PRO)","Gemini API key (PRO only)"),
        ["enable_cloud"]=("Увімкнути хмарне AI-виправлення (PRO)","Enable cloud AI correction (PRO)"),
        ["save"]=("Зберегти","Save"),["check_pro"]=("Перевірити PRO","Check PRO"),
        ["pro_not_checked"]=("Статус PRO не перевірено","PRO status not checked"),
        ["buy_pro"]=("Придбати UASwitcher PRO","Buy UASwitcher PRO"),
        ["ad_title"]=("Реклама від UA Project Manager","Advertising from UA Project Manager"),
        ["no_ads"]=("Наразі рекламних пропозицій немає.","No advertising campaigns are available right now."),
        ["key_note"]=("Без власного проксі. API-ключ надсилається напряму Google і зберігається в Windows DPAPI.","No proxy server. The API key is sent directly to Google and stored using Windows DPAPI."),
        ["cloud_consent"]=("Погоджуюся надсилати неприхований текст до Google Gemini. На безкоштовному тарифі Google може використовувати запити для покращення своїх продуктів; не надсилайте конфіденційні дані.","I agree to send non-private text to Google Gemini. Google may use free-tier requests to improve its products; never send confidential data."),
        ["model"]=("Модель AI","AI model"),["pricing_link"]=("Тарифи Google API","Google API pricing"),["email_placeholder"]=("Email покупця","Purchaser email"),["api_key_placeholder"]=("Ключ Gemini API","Gemini API key"),["cost_note"]=("Короткі запити зазвичай коштують частки цента; ціна залежить від моделі й тарифу Google.","Short requests typically cost fractions of a cent; pricing depends on the Google model and plan."),
        ["ready"]=("Статус: готовий","Status: ready"),["paused"]=("Статус: пауза","Status: paused"),
        ["subtitle"]=("Локальний помічник розкладки клавіатури","Local-first keyboard layout assistant"),["saved"]=("Налаштування збережено","Settings saved"),
        ["pro_active"]=("PRO активовано","PRO is active"),["free_license"]=("Free — активної ліцензії не знайдено","Free — no active license found"),
        ["service_missing"]=("PRO-послугу не налаштовано в UA Project Manager","PRO service is not configured in UA Project Manager"),
        ["price_prefix"]=("Ціна: ","Price: "),["pro_check_failed"]=("Не вдалося перевірити: ","Could not verify: "),
        ["release_missing"]=("Реліз GitHub не знайдено","GitHub release not found"),["update_failed"]=("Не вдалося перевірити оновлення: ","Update check failed: "),
        ["updates"]=("Перевірити оновлення","Check for updates"),["update_found"]=("Доступна нова версія","A new version is available"),
        ["up_to_date"]=("Встановлено останню версію","You have the latest version"),
        ["manual_ai_hotkey"]=("Ручне AI-виправлення виділеного тексту: Ctrl+Shift+J (лише PRO, за вашою командою)","Manual AI correction for selected text: Ctrl+Shift+J (PRO only, on demand)")
    };
    public static string Get(string key) => Text.TryGetValue(key,out var pair) ? (Current==UiLanguage.Ukrainian?pair.Uk:pair.En) : key;
}