/* يعمل قبل أول رسم لمن لم يختر وضعاً: يتبع إعداد جهازه. */
if (matchMedia('(prefers-color-scheme: dark)').matches) document.documentElement.dataset.theme = 'dark';
