# WordDuelLibrary3D | تقرير المراحل 11–14

النسخة محل المراجعة هي carde-6000.0.40f1 بتاريخ 14 ديسمبر 2026. التغييرات في النسخة دي بس. الأصل carde وملفات النشر القديمة ما اتعدلوش. المراجع هي طلب المراحل 11–14 والخطة الموجودة في Assets/Plans/word-duel-phase-1-architecture-ugui.md والتعليمات اللاحقة في المحادثة. ما لقيتش وثيقة GDD شاملة مستقلة. لو فيه مواصفات خارج الملفات دي فهي خارج التقييم.

**Done** يعني التنفيذ موجود وفيه دليل بالكود أو اختبار موضح تحت. **Partially** يعني فيه جزء ناقص أو اختبار لازم يتم على جهاز أو شبكة حقيقية. **Not done** يعني العنصر مش موجود أو اتأجل. الحالة مش شهادة جاهزية للنشر. مسارات الكود في الجداول نسبية لـ Assets/Scripts، إلا لو مكتوب Assets أو اسم ملف في جذر المشروع.

## 11 | الإعدادات والتعليم وإتاحة الاستخدام

| البند | الحالة | مكانه وما تم |
|---|---|---|
| الإعدادات المتحركة بنفس شكل اللعبة | Done | UI/ScreenManager.cs وUI/DuelPreferencesPanel.cs وUI/DuelButtonFace.cs. انتقال عند فتح الشاشة، ومراعاة تقليل الحركة. |
| Master / Music / SFX / Voice / UI | Done | Audio/AudioManager.cs وAssets/Resources/DuelMixer.mixer. مستويات محفوظة. الموسيقى الخلفية مقفولة حسب الطلب السابق عبر BackgroundScoreEnabled. شريط Music بيتحكم في طبقة الأجواء المتاحة. |
| اختيار الميكروفون ومقياس الاختبار | Partially | UI/DuelPreferencesPanel.cs وAudio/DuelVoice.cs. موجود، مع إنهاء آمن للاختبار عند فصل الجهاز. محتاج اختبار صلاحيات وجهاز حقيقي على كل منصة. |
| الجودة Low / Medium / High | Done | VFX/DuelVisuals.cs وUI/DuelPreferencesPanel.cs. |
| Reduce motion وCamera shake | Done | UI/DuelAccessibility.cs وVFX/DuelVisuals.cs وTable/TableAnimator.cs. |
| Subtitles والتعليقات للأصوات المهمة | Done | UI/DuelAccessibility.cs، CaptionSound للأدوار والسحب والتسجيل والنتيجة والوقت. دي إشارات للأصوات، مش تفريغ صوت اللاعبين. |
| UI scale وحجم النص | Done | UI/ScreenManager.cs وUI/DuelWidgets.cs. قياس آمن 82–100% وحجم نص 90–130%. سقف الواجهة 100% لمنع الخروج عن المنطقة الآمنة. |
| إنجليزي وعربي RTL ومحتوى تعليمي إنجليزي | Partially | UI/DuelLocale.cs وAssets/Resources/DuelLocale/Arabic.txt وNotoSansArabic-Regular.ttf. أضفت مفاتيح للإعدادات الجديدة والتدريب والتقرير. رسائل ديناميكية من السيرفر وبعض شروحات التصحيح بالإنجليزي. محتاج فحص بصري للنص المختلط على الموبايل. |
| عنوان السيرفر والتوكن | Done | UI/DuelPreferencesPanel.cs وNet/NetClient.cs. العنوان محفوظ، التوكن في الذاكرة. |
| الصعوبة والحد الأدنى | Done | UI/DuelPreferencesPanel.cs وOnlineDuel.cs. الصعوبة Easy/Normal/Hard مستقلة عن حد 2 أو 3 حروف. |
| الاحتفاظ بالدور | Done | Settings → Cards → Keep turn. مقفول افتراضيًا. مع التشغيل التخمين الصح يدي سؤال كمان بعد ما صاحب الكارت يسحب، في حدود 10 أسئلة مشتركة. آخر سؤال ينقل الدور. الخسارة والكتاب بالتبادل. الاختيار عند إنشاء الروم ويُحفظ في الإعادة. |
| أول تشغيل وإعادة الشرح | Done | DuelHud.cs وUI/DuelTutorial.cs. PlayerPrefs: DuelTutorialSeen. من القائمة Tutorial أو Settings → Replay tutorial. |
| تدريبات 1 و2 | Done | UI/DuelTutorial.cs. بومة وسهم وتمرين مميّز، اختاري B واطلبيه، وردّي Yes على سؤال C حسب الأربع كروت. |
| تدريب 3 | Done | نفس الملف. اسمعي الكلمات الخمسة لحرف G من جدول الدروس، واختاري الكلمة المسموعة. التدريب محاكاة استماع. في الماتش الفعلي بتسجلي الكلمة فقط. |
| تدريبات 4 و5 و6 و7 | Done | رتبي CAT ثم اختاري فعل الماضي saw ثم sat وlooked ثم ارسلي القصة. خصم التدريب مكتوب مسبقًا. |
| المساعدة من الطاولة | Done | UI/DuelTutorial.cs. زر ? وF2. القواعد بتتغير حسب إعداد الدور الفعلي. |
| التنقل وحلقات التركيز | Partially | UI/DuelAccessibility.cs وUI/DuelWidgets.cs وDuelHud.cs. Tab وShift+Tab والأسهم وEnter وEsc وPage Up/Down. أضفت InputActions للحروف والتأكيد والإلغاء وفحص العنصر المحدد للتمرير. محتاج تجربة كل النوافذ بلوحة مفاتيح فقط. |
| ألوان بديلة | Partially | UI/DuelAccessibility.cs. أزرق وبرتقالي وعلامات نصية. ما اتعملش اختبار تباين لكل الخلفيات ومختلف أنواع عمى الألوان. |

## 12 | الملف المحلي

| البند | الحالة | مكانه وما تم |
|---|---|---|
| اسم وصورة | Done | Core/DuelProfile.cs وUI/DuelProfileScreen.cs. غطاء أزرق أو أحمر أو بومة أو كتاب. Local profile واحد للجهاز. |
| الإحصائيات | Done | عدد الماتشات والفوز والحروف المتقنة والكلمات وأعلى قصة. RecordResult بيمنع تكرار النتيجة لنفس الروم والمقعد. |
| حفظ الإعدادات | Done | PlayerPrefs للخيارات، JSON للملف تحت DuelLocalProfile. مش مزامنة بين الأجهزة. |
| تقرير التعلّم | Done | Core/DuelProfile.cs وUI/DuelScreens.cs وUI/DuelProfileScreen.cs. Result → Learning report للماتش وProfile للإجمالي. الحروف من retry، الكلمات من words وpractice، الأخطاء من grammar. اتضافت تسميات لترتيب الكلمات والجمل الناقصة والمعنى. |
| شارة الاستمرارية | Done | Core/DuelProfile.cs وUI/DuelProfileScreen.cs. يوم محلي واحد لكل يوم فيه ماتش مكتمل، انقطاع يوم يرجعها للصفر لحد الماتش التالي. الحركة بتتقفل مع Reduce motion. ما فيش احتساب رجعي للأيام القديمة. |

## 13 | الإصلاحات التقنية

| البند | الحالة | مكانه وما تم |
|---|---|---|
| قص الكروت قرب Z | Partially | DuelHud.LetterRect بيحسب الصفوف 7/7/7/5 وبيوسّط آخر صف، على عرض 540 و690. كل حرف له زر منفصل. UI/ScreenManager.cs يحترم safe area. محتاج مراجعة بصرية على شاشات فعلية. |
| JSON للشبكة | Done | Net/NetClient.cs بقى يستخدم Newtonsoft.Json. اختبارات steps وissues.choices وyourStats، ورفض step خارج النطاق. Assets/WordDuelNetwork/link.xml لحماية حقول الشبكة وقت stripping. JsonUtility لسه مستخدم للحفظ المحلي والملفات الداخلية المتوافقة. |
| مقارنة الحالة | Done | Core/GameStateStore.cs. تجاهل النسخ القديمة والمتكررة، فصل الرومات، التعامل مع تكرار نفس الحرف وتغيّر معرّف المحاولة. |
| دورة حياة الموارد | Partially | OnlineDuel.cs وAudio/DuelVoice.cs وAudio/AudioManager.cs وUI/DuelPreferencesPanel.cs وTable/TableAnimator.cs وNet/NetClient.cs. إلغاء الاشتراكات وإيقاف coroutines وتنظيف التسجيل والمعاينة والخط المؤقت والطلبات. فيه تنظيف لخامات الطاولة والمؤثرات بالفعل. قياس الذاكرة الطويل في Profiler مطلوب. |
| توزيع الرزمة | Done | UI/DuelPreferencesPanel.cs وUI/DuelScreens.cs وUI/MultiplayerHud.cs وNet/LocalDuelServer.cs وServer/duel.py. 26 نسخة واحدة، 52 نسختين، أو Vowel boost للرزمة 52. AEIOU ثلاث نسخ، JQVXZ نسخة، باقي 16 حرف نسختين. 15 + 5 + 32 = 52. كل لاعب يبدأ بأربع كروت. |
| معلومات الكمبيوتر | Done | Net/LocalDuelRules.cs وServer/computer.py. تقدير المتبقي حسب التوزيع المعلن واليد الخاصة والحركات العامة. |
| انتقال الدور بعد practice وwordVoice | Done | Server/duel.py وNet/LocalDuelServer.cs. في النمط الموجّه الموافقة الكتابية بتفتح التسجيل من غير نقل الدور، Unclear بيسمح بالإعادة، الموافقة الصوتية بتمنح 4 وتنقل الدور مرة واحدة أو تنهي الماتش لو اكتملت شروطه. |
| اختبارات Python | Done | Server/test_language.py وtest_duel.py وtest_multiplayer.py. القاموس والقواعد والرزمة والأدوار والنهاية والتزامن والأعطال. |
| اختبارات Unity | Done | Assets/Tests/Editor/WordDuel.EditMode.asmdef وStateTests.cs وLibraryTests.cs. راجعي النتائج تحت. |
| لوحة F1 | Done | UI/DuelDebug.cs. فقط Editor وDevelopment Build. FPS وRefresh JSON مع إخفاء بيانات الجلسة والصوت. Give letters وSkip phase وOpponent step في الفردي فقط. ممنوع تغيير نتيجة روم أونلاين. الجولة المعدلة لا تتسجل في إحصائيات الحساب. اختاري Opponent step لما مفيش رد أو سحب مطلوب منك. |


## 14 | مراجعة بنود خطة التصميم وباقي الطلبات المتاحة

| البند | الحالة | الدليل والحدود |
|---|---|---|
| المكتبة والكتابين وإعادة استخدام رسم الطاولة | Done | Assets/Scenes/WordDuelLibrary3D.unity وTable/TableAnimator.cs ومراجع OnlineDuel.cs. |
| بنية uGUI وTMP ومدير الشاشات | Done | DuelHud.cs وUI/ScreenManager.cs وUI/DuelWidgets.cs. الإنشاء وقت التشغيل. |
| prefab جذر منفصل وتجربة مقارنة قبل وبعد ونقل كل الثوابت إلى DuelSettings | Partially | Core/DuelSettings.cs وAssets/Resources/DuelSettings.asset موجودين. فيه مقاسات وأزمنة داخل الكود، ومفيش مجموعة صور مقارنة كاملة. |
| اختيار صعوبة ودخول فردي وإنشاء ولصق وانضمام وخروج | Done | UI/DuelScreens.cs وOnlineDuel.cs. الكود 8 خانات. |
| فردي بدون إنترنت وذكاء الخصم | Done | Net/LocalDuelServer.cs وNet/LocalDuelRules.cs وServer/computer.py. ثلاث درجات. تكرار حرف ممكن لو اتسحب من جديد أو فيه نسخ إضافية. |
| أربع كروت واختيار A–Z وإجابة Yes/No وسحب بديل يدوي | Done | DuelHud.cs وUI/DuelScreens.cs وServer/duel.py. السحب من الرزمة لصاحب الكارت اللي اتاخد، والكمبيوتر بيحاكي السحب. |
| دور واضح، نقاط، توست وحالة انتظار واتصال | Partially | UI/MultiplayerHud.cs وDuelHud.cs وOnlineDuel.cs. لازم فحص تداخل الرسائل أثناء تأخير الشبكة والضغط المتكرر وعند فتح الإعدادات. |
| النقاط والنهاية في اللعب السريع | Done | Net/LocalDuelServer.cs وServer/duel.py. التخمين الصح +1، إتمام الخمس أمثلة +2، كلمة تدريب أو كلمة كتاب مقبولة +4، جملة +8، قصة +16. حتى 10 أسئلة مشتركة ثم حتى 6 أدوار كتاب. الفوز المبكر بالقصة المقبولة مع تصفية المطلوب، وإلا مقارنة النقط أو تعادل عند النهاية. |
| خسارة الحرف والصوت | Partially | Audio/DuelVoice.cs وCore/PhonicsAcoustics.cs وCore/PronunciationJudges.cs. التدريب فورًا مع صوت حرف وحركة ومثال، التسجيل للكلمة فقط. نجوم وتقييم محلي محدود، مش ضمان لصحة النطق لكل لهجة. WebGL لا يدعم الميكروفون هنا. |
| الكتاب والتحليل | Done | Core/BookEnglish.cs وServer/language.py وBook/BookNotes.cs. حروف الفوز لبناء كلمات الكتاب، مسموح بتكرار الحرف، الفاقد للتدريب منفصل. جملة من 4 كلمات على الأقل فيها كلمة محفوظة، قصة 3 جمل فيها الجملة المحفوظة. فحص قواعد وزمن وإملاء محدود بقواعد وقاموس. |
| مراجعة الطرف التاني وإعادة المحاولة | Partially | Server/duel.py وAudio/DuelVoice.cs. الاختبارات الآلية غطت الانتقال، وسماع الطرفين من جهازين محتاج تجربة. |
| النقل وتجاهل الردود القديمة وإلغاء الجلسة | Done | Net/NetClient.cs وCore/GameStateStore.cs وOnlineDuel.cs. مقارنة اللقطات ونسخ الحالة ومعرّفات الطلبات. |
| سجل أحداث متسلسل لاسترجاع كل حركة فائتة | Not done | Core/GameStateStore.cs بيقارن آخر حالة. ممكن حركات وسيطة ما تظهرش وقت الانقطاع. |
| طابور عرض مستقل بحد أقصى وفحص تزاحم الحركات | Not done | Table/TableAnimator.cs فيه تحريك وإلغاء، مفيش اختبار كامل لطابور مستقل. |
| محاكاة النقل الوهمي والأخطاء ومدة ظهور الانتظار | Not done | Net/NetClient.cs. اختبارات HTTP حقيقية محلية موجودة، اختبارات Fake IDuelTransport لكل التوقيتات مش موجودة. |
| 8. احتفال الفوز والخسارة والكاميرا والكتاب والتاج والأشعة والكونفيتي والألعاب النارية | Partially | UI/VictoryPresentation.cs وVFX/TableVictory.cs وAudio/AudioManager.cs. المؤثرات موجودة، دقة التوقيت والحركة البطيئة وتفاعل الإضاءة محتاجين مشاهدة. |
| 8. نطق القصة وتظليل الكلمات والبديل المتزامن | Partially | Audio/StoryNarration.cs وAssets/StreamingAssets/WordDuel/Speech.ps1 وWordDuelStory.mm وDuelSpeechProgress.java. PlatformTTS وFallbackTTS موجودين. التزامن والصوت بيعتمدوا على النظام. CloudTTS مؤجل عمدًا. |
| 8. النتيجة والإحصائيات وأفضل كلمة والقصة والنسخ والعودة وإعادة اللعب | Done | UI/VictoryPresentation.cs وUI/DuelScreens.cs وServer/duel.py. الأونلاين ينتظر موافقة الطرفين ويدعم الرفض. |
| 9. Mixer والصوت | Done | Audio/AudioManager.cs. Hover Click KeyPress KeySelect Ask Deal Flip Whoosh Land Win Lose Penalty Shuffle Page Quill Ink Accepted Rejected Tick MicStart MicStop Recording Approve Reject Toast Turn Victory Defeat PanelIn PanelOut Cheer Join. |
| 9. أجواء المكتبة وموسيقى هادئة وتوتر وفوز | Partially | Audio/AudioManager.cs. طقطقة ونار وورق وخشب. طبقات الموسيقى مقفولة بطلبك، انتقال الثانية بين الطبقات غير مختبر سمعيًا. |
| 9. مؤثرات وجودة وURP | Partially | VFX/LibraryPolish.cs وDuelVisuals.cs وTableMagic.cs وTableVictory.cs وAssets/Resources/DuelMagic.shader وDuelInkReveal.shader. شموع وغبار وأشعة وأثر كارت وعمودين وتوهج وذوبان وحبر ورموز ونجوم واحتفال ونبض. راجعي Bloom وVignette والألوان وDOF مع نافذة كاملة وتدرج الجودات على الأجهزة. |
| 10. الانتظار الطويل والصوت | Done | Server/duel.py وNet/NetClient.cs. version لكل روم وانتظار حتى 25 ثانية و204 عند الثبات. الصوت بطلب منفصل حسب معرّفه. |
| 10. الاسترجاع والوقت | Partially | OnlineDuel.cs وUI/MultiplayerHud.cs وServer/duel.py. مهلة انقطاع 60 ثانية. توقيت عادي 60/120 وفي السريع حدود 35/75. اختبري العدّ والتنبيه آخر عشر ثوانٍ والتخطي على جهازين. |
| 10. انتظار الكرسي والمشاركة والإلغاء والانضمام والإيموجي | Partially | UI/MultiplayerHud.cs وUI/DuelScreens.cs. 6 تعبيرات بمهلة. المشهد والحركة محتاجين مراجعة مرئية. |
| 10. صحة السيرفر والحماية وإعداد النشر | Done | Server/duel.py وREADME.md وDockerfile وrequirements.txt وrun_server.bat وrun_server.sh. حد للرومات وتنظيف ومعدل طلبات وفحص حجم ومدخلات وhealth وخيارات origin وtoken. ده مش اختبار تحميل أو ضمان عدد غير محدود. |
| 10. تشغيل تلقائي | Done | DuelEditorServer.cs للمحرر. الفردي داخل اللعبة C#، فمش محتاج Python مرفق. لانشر Python مستقل للماك غير متوفر. |
| نشر عام وإعادة بناء التطبيقات | Not done | WordDuel-Render-Phase14.zip حزمة سيرفر فقط. لا تم رفعها ولا اتبنت نسخ Windows أو Android أو iOS أو اتغير itch.io. |

## الحزم وضبط المشروع

- افتحي النسخة في Unity 6000.0.40f1. سيبي Package Manager يستعيد Packages/manifest.json وPackages/packages-lock.json. الاعتماديات المستخدمة URP 17.0.4 وuGUI 2.5.0 مع TMP وInput System 1.19.0 وTest Framework 1.4.6 وNewtonsoft JSON 3.2.1 من القفل. مفيش حزمة إضافية مطلوبة الآن. احتفظي بموارد TMP والخط العربي. الحزم التانية الموجودة زي Unity AI Assistant مش مطلوبة للتقييم التعليمي. مفيش Photon أو Mirror.
- Build Profiles → Scene List. أول مشهد مفعّل Assets/Scenes/WordDuelLibrary3D.unity. راجعي MainCamera وURP في Graphics وQuality وPost Processing على الكاميرا. Active Input Handling = Both. EventSystem واحد وGraphicRaycaster وCanvasScaler. سيبي OnlineDuel مربوط بـ26 حرف و4 كروت لكل ناحية و16 موضع رزمة. الإعدادات الافتراضية من Resources/DuelSettings.asset. احتفظي بـResources/DuelMixer.mixer وجروبات Master وMusic وSFX وVoice وUI وبـAssets/WordDuelNetwork/link.xml.
- Build Support حسب المنصة من Hub. Android يحتاج SDK وNDK وOpenJDK وصلاحية RECORD_AUDIO والإنترنت للأونلاين. iOS محتاج وصف إذن الميكروفون وMac مع Xcode والتوقيع. اختبري نسخة Release بدون F1 وDevelopment للاختبار. خلي الاتصال العام HTTPS. ما تحطيش أسرار مقدم خدمة في Unity. ثبتي صوت إنجليزي محلي على النظام للنطق واختبري غيابه.
- Python 3.12 للسيرفر، مفيش مكتبات تشغيل خارجية. pytest للاختبارات فقط. .NET 8 لتشغيل LearningChecks.ps1. اختبارات Unity من Test Runner → EditMode → WordDuel.EditMode. اختبار فتح المشهد والدخول لـPlay بيشتغل في batch فقط لحماية المشهد المفتوح. مثال من PowerShell بعد غلق نسخة الاختبار وحفظ شغلك

```powershell
python -B -m pytest -q -p no:cacheprovider Assets/Scripts/Server
.\LearningChecks.ps1
& 'C:\Program Files\Unity\Hub\Editor\6000.0.40f1\Editor\Unity.exe' -batchmode -nographics -projectPath "$PWD" -runTests -testPlatform EditMode -assemblyNames WordDuel.EditMode -testResults "$PWD\results.xml" -logFile "$PWD\tests.log"
```

## الأصول المؤقتة أو الاختيارية

- راجعي PLACEHOLDERS.md. كل الأحداث المسماة في صف الصوت فوق معمولة برمجيًا بما فيها التصفيق والفانفار والخسارة. للاستبدال اربطي AudioClip لكل حدث في Audio/AudioManager.cs بنفس الجروب. كمان فيه 3 طبقات موسيقى وخلفية النار والورق والخشب. خلي الموسيقى مقفولة لحد ما تقرري تشغيلها.
- 110 ملفات مقاطع و109 ملفات أمثلة في Assets/Resources/Phonics وPhonicsWords. بدّلي أي نطق غير مناسب بتسجيل مدرّس واضح بنفس الاسم، وراجعي Assets/Resources/PhonicsGuide.txt وServer/Resources/DuelPhonicsWords.txt. الصور الاختيارية PhonicsImages غير مضافة، فيه بديل مرسوم في UI/PhonicsGraphic.cs. تأكدي من مطابقة كل مثال قبل التوزيع.
- رسومات DuelHUD والوجهين المقصوصين والبومة والكتاب والسهم وشارة الأيام وشكل الشخص المنتظر وأيقونات التعبير والتاج والزينة قابلة للاستبدال في UI/DuelProfileScreen.cs وDuelTutorial.cs وMultiplayerHud.cs وVictoryPresentation.cs. المؤثرات الإجرائية في ملفات VFX المذكورة فوق ممكن تفضلي مستخدماها.
- الخط الإنجليزي Georgia من النظام أو بديل TMP. لو هتوزعي خط مضمّن اختاري خط مرخّص. حافظي على رخصة Noto Sans Arabic وملفات ترخيص قاموس النطق. مفيش ضرورة لشراء أصول. القائمة حسب الملفات والخطة المتاحة، مش تدقيق حقوق لكل أصل خارجي.

## الدمج المستقبلي للذكاء الاصطناعي

| الواجهة | مكان التوصيل والخطوة الناقصة |
|---|---|
| ISpellChecker | Core/OfflineEnglish.cs وCore/BookEnglish.cs. حقن بديل عند تكوين LocalDuelServer في OnlineDuel.cs، ونظيره Server/language.py للأونلاين. إرجاع التصحيح والاقتراحات مع fallback للقاموس. |
| IGrammarChecker | نفس المسار. حافظي على بنية issues وchoices ونوع الخطأ والزمن. لازم اختبار دقة الاقتراحات وسلامة المعنى. |
| IPronunciationJudge | Core/OfflineEnglish.cs وCore/PronunciationJudges.cs. LocalPhonicsJudge وExampleWordJudge وPeerJudge. افصلي الاعتماد على نوع WindowsSpeech قبل توصيل مزود جديد. CloudAIJudge غير مفعّل. على السيرفر راجعي Server/computer.py عند pronunciation_review وServer/duel.py عند judge. محتاج مزود بيفهم الصوت أو نموذج نطق فعلي، ومعايرة النجوم ضد الصمت والكلام الغلط واللهجات. |
| ITextToSpeech | Audio/StoryNarration.cs عند اختيار الراوي وUI/VictoryPresentation.cs. CloudTTS مجرد stub، فضّلي PlatformTTS ثم FallbackTTS. لو اتضاف مستقبلًا محتاج صوت وتوقيت كلمات. IWordSpeech للأمثلة منفصل. |

الأربع واجهات دي نقاط توسعة. الربط السحابي الكامل **Not done**. مسار Gemini النصي الاختياري في Book/BookNotes.cs وServer/duel.py عند teach وteacher_request منفصل ومش اختبار للنطق. مفيش مفاتيح أو مكالمة خدمة حقيقية في التحقق. أي تكامل لاحق يحتاج موافقة واضحة قبل رفع تسجيل، سياسة خصوصية وحذف، سقف للتكلفة، مهلة زمنية، فحص الرد والتعامل مع الانقطاع، والحفاظ على اللعب الفردي المحلي.

## خطوات القبول اليدوي المطلوبة

### مشتركة

1. على مستخدم اختبار جديد تأكدي إن الشرح ظهر أول مرة بس. جربي الخطأ ثم الصح في الخطوات السبعة. اقفلي وافتحي، أعيدي الشرح من القائمة ومن Settings. جربي ? وF2 في الدور وأثناء الانتظار. ما تمسحيش بيانات حسابك الأساسي.
2. غيّري كل سلايدر واسمعي الفرق، اختاري ميكروفون وشوفي المقياس مع الكلام والصمت، ارفضي الإذن ثم اسمحي، افصليه أثناء الاختبار. اقفلي اللعبة وافتحي وتحققي من الحفظ. بدّلي اللغة، خلي الحروف والكلمات وكود الروم إنجليزي سليم. راجعي السطر المختلط واهتزاز الكاميرا وتقليل الحركة والترجمة والألوان.
3. استخدمي Tab وShift+Tab والأسهم وEnter وEsc بس على كل شاشة بما فيها التسجيل والمراجعة والنتائج والنوافذ. اتأكدي من حلقة التركيز والتمرير وإن الكتابة واللصق في حقل مش بيبعتوا تخمين. جربي كل الحروف باللمس والماوس وبالكيبورد والضغط قبل اختيار حرف أو مرتين بسرعة.
4. كرري على 1920×1080 و1280×720 و1024×768 و2560×1440 و3440×1440 وموبايل بنوتش. كبّري الخط لأقصى درجة، اتأكدي إن X Y Z ظاهرين كاملين وقابلين للضغط ومفيش نص فوق بعضه خصوصًا وقت الخسارة. قارني Low/Medium/High وفتح وغلق لوحة كاملة.
5. في Profiler سجّلي عدد AudioClip وMaterial والطلبات والاشتراكات بعد الإحماء، كرري 10 دورات دخول وتسجيل وخروج وتغيير مشهد. اتأكدي إن مفيش زيادة مستمرة أو أخطاء Console. في Editor أو Development جربي F1 والـJSON وFPS والأوامر الفردية فقط. تأكدي إن الماتش المعدّل ما اتحسبش. 

### فردي

1. افصلي الإنترنت وابدئي Normal بـ26 كارت والاحتفاظ بالدور مقفول. اتأكدي إن كل لاعب معاه 4. اطلبي حرف، راقبي الرد الصحيح وزيادة النقطة وسحب البديل من الرزمة ثم انتقال الدور. لما الكمبيوتر يسأل، جربي إجابة غلط عن يدك ثم الصح.
2. اخسري حرف، اتأكدي من ظهور التدريب فورًا. اسمعي الخمس أمثلة وسجلي كلمة المثال بس. جربي صمت وكلمة مختلفة ثم نطق واضح. راجعي النجوم والإعادة وإتمام التدريب ثم انتقال الدور مرة واحدة. تابعي تدريب الكمبيوتر.
3. اعملي كلمة تدريب وسجليها، راجعي إن الكلمات دي مش بتدخل قصة الفوز. اعملي كلمة من الحروف المكسوبة، اكتبي جملة غلط وراجعي التصحيح والنوع والزمن، صححيها ثم اكتبي قصة. اختبري انتهاء الوقت والنقط والتعادل والفوز المبكر.
4. اسمعي القصة وراجعي التظليل والكاميرا والبديل بدون صوت. انسخي القصة، قارني التقرير بالـProfile بعد إعادة التشغيل. أعيدي نفس اليوم ثم يوم متتالي ثم بعد يوم فائت للشارة.
5. كرري Easy وHard مع 52 عادي وVowel boost، حد 2 ثم 3 وKeep turn شغال. النجاح يدي سؤال إضافي في حدود الجولة، والخسارة تنقل الدور. جربي إعادة اللعب والعودة للقائمة.

### أونلاين

1. استخدمي عميلين من نفس التحديث. شغلي Server/run_server.bat مرة واحدة أو استخدمي سيرفر المحرر. افتحي /health وتحققي من الاستجابة. لنفس الجهاز استخدمي http://127.0.0.1:8766 أو البورت اللي ظهر في Settings. لشبكتين مختلفتين الاتنين لازم يستخدموا نفس عنوان HTTPS العام للسيرفر المنشور. التوكن لو مفعّل يتدخل عند الطرفين. تشغيل السيرفر على نسخة واحدة لأن الرومات في الذاكرة. التحديث أو إعادة التشغيل بينهي الرومات النشطة.
2. اختاري الإعدادات وCreate Online Room. جربي الإلغاء ثم اعملي روم تاني. انسخي الكود، جربي كود غلط ثم Paste وJoin Room بالكود الصح. راقبي الكرسي وحركة الانضمام والاسم والدور ونفس قواعد الرزمة عند الاتنين.
3. بدّلوا الأدوار، جربوا الصح والسحب والخسارة وتسجيل الصوت من الناحيتين. اسمعي قبل القرار، جربي رفض وإعادة ثم قبول. كلمة التدريب متغيّرش الدور قبل قبول التسجيل. راقبي عدم تكرار النقط أو السحب. جرّبي التعبيرات الستة والمهلة.
4. افتحي الإعدادات والخصم بيلعب، اقطعي الاتصال أقل من 60 ثانية ثم ارجعي لنفس المقعد وبعدين اختبري أكتر من المهلة في ماتش منفصل. راقبي العداد والنتيجة. اختبري مهلة الدور والتنبيه والعقوبة مع تشغيلها وقفلها. راقبي ثبات الحالة و204 وعدم تنزيل نفس الصوت في كل طلب، وتأخير أقل وأكبر من 300ms.
5. كمّلوا الكتاب والمراجعات حتى النتيجة عند الطرفين. قارني التقرير، اختبري طلب إعادة ثم رفض، وبعدها قبول من الطرفين وبدء روم نظيفة بنفس القواعد. كرري مع Keep turn بالعكس. جربي الخروج وإعادة الدخول من غير ظهور حالة قديمة.

## نتائج التحقق في الجلسة

- نجح 50 اختبار pytest للسيرفر. نجح فحص HTTP محلي من حزمة السيرفر الجديدة بمقعدين. ده مش اتصال إنترنت بين جهازين.
- LearningChecks.ps1 نجح في 50 فحص. شمل فحوص صوت اصطناعي 16 و44.1 و48 كيلوهرتز وصمت وقنوات، واختبار قواعد محلية بحالات مجهزة وصولًا للقصة والفوز. ده مش تقييم دقة لصوت طفلة حقيقي.
- تجميع C# باستخدام مراجع Unity وتعريفات Editor وWindows وAndroid وiOS وWebGL نجح. ده مش إنشاء أو تثبيت تطبيقات فعلية.
- Unity 6000.0.40f1 على نسخة اختبار معزولة، 10 من 10 نجحوا، بدون أي اختبار متخطّي. تفاصيل في Phase14-UnityTests.csv. شملت حقول JSON المتداخلة والبيانات غير الصالحة وتكرار الحالة وانتقال التحدي والفوز وحساب الأيام ومواضع الأزرار في مقاسين وترتيب كود إنجليزي وسط العربي ومراجع المشهد. BatchLibrarySmoke دخل Play Mode وفتح خطوات الشرح والإعدادات والبروفايل وبدأ فردي وتحقق من نشاط 26 مفتاح وفتح القواعد ورجع للقائمة. الاختبار بيستدعي التنقل برمجيًا في وضع بدون رسم، مفيش حكم بصري أو لعب كامل بصوت حقيقي. حافظي على Assets/Univeral FX Shader/Prefab/Vortex.prefab وتوابعه، المشهد بيستخدمه أربع مرات.
- لم يتم اختبار الميكروفون الحقيقي أو جودة الرسم على موبايل أو جلسة جهازين على شبكتين أو قياس ذاكرة طويل. قائمة الخطوات فوق خطة اختبار يدوي، مش نتائج نجاح.
