(() => {
  if (!/^(?:(?:www|tiniapps)\.)?runlumi\.app$/.test(location.hostname)) return;

  const pageLocation = () => location.origin + location.pathname;
  const pageReferrer = () => {
    if (!document.referrer) return '';
    try {
      const referrer = new URL(document.referrer);
      return referrer.origin === location.origin
        ? referrer.origin + referrer.pathname
        : referrer.origin + '/';
    } catch {
      return '';
    }
  };

  window.dataLayer = window.dataLayer || [];
  function gtag(){window.dataLayer.push(arguments);}
  gtag('js', new Date());
  gtag('config', 'G-V8Y0WNBFML', {
    page_location: pageLocation(),
    page_referrer: pageReferrer(),
    allow_google_signals: false,
    allow_ad_personalization_signals: false,
  });
  const tag = document.createElement('script');
  tag.async = true;
  tag.src = 'https://www.googletagmanager.com/gtag/js?id=G-V8Y0WNBFML';
  document.head.appendChild(tag);
})();
