(() => {
  if (!/^(?:(?:www|tiniapps)\.)?runlumi\.app$/.test(location.hostname)) return;
  window.dataLayer = window.dataLayer || [];
  function gtag(){window.dataLayer.push(arguments);}
  gtag('js', new Date());
  gtag('config', 'G-V8Y0WNBFML', {
    page_location: location.origin + location.pathname,
    page_referrer: location.origin + '/',
    allow_google_signals: false,
    allow_ad_personalization_signals: false,
  });
  const tag = document.createElement('script');
  tag.async = true;
  tag.src = 'https://www.googletagmanager.com/gtag/js?id=G-V8Y0WNBFML';
  document.head.appendChild(tag);
})();
