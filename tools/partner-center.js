// Fills in Partner Center's submission forms from the browser's console or an agent's page-script tool.
// Guide: docs/agents/store-submission.md. Paste the whole file on the form's page, then call one step, for example
//   await pc.savePackages()
// A page load clears it, so paste it again on every page. Every step throws when the page is not what it expects:
// stop there and look. Nothing here signs in, accepts terms or reserves names.
globalThis.pc = (() => {
  const wait = ms => new Promise(r => setTimeout(r, ms));
  const all = selector => [...document.querySelectorAll(selector)];
  const one = selector => { const e = document.querySelector(selector); if (!e) throw new Error('Not on this page: ' + selector); return e; };
  const need = (ok, message) => { if (!ok) throw new Error(message + ' [' + document.title + ']'); };
  const put = (e, value) => {
    const type = e.tagName === 'TEXTAREA' ? HTMLTextAreaElement : HTMLInputElement;
    Object.getOwnPropertyDescriptor(type.prototype, 'value').set.call(e, value);
  };
  const set = (e, value) => { put(e, value); for (const t of ['input', 'change', 'blur']) e.dispatchEvent(new Event(t, { bubbles: true })); };
  const button = (selector, text) => {
    const found = all(selector).filter(b => (b.innerText || b.value || '').trim() === text);
    need(found.length === 1, `Expected one "${text}" button, found ${found.length}`);
    return found[0];
  };
  const later = e => { setTimeout(() => e.click(), 300); }; // return first: the click can replace the page
  const choose = (name, text) => {
    const list = one(`[name=${name}]`), option = [...list.options].find(o => o.text === text || o.value === text || o.value.endsWith(': ' + text));
    need(option, `${name} has no "${text}": ${[...list.options].map(o => o.text).join(', ')}`);
    list.value = option.value; list.dispatchEvent(new Event('change', { bubbles: true }));
  };

  return {
    // .../properties. Fills in, does not save: check the page, then press Save.
    async properties(category, subcategory, privacyUrl = 'https://runlumi.app/windows/privacy/') {
      choose('CategorySelect', category); await wait(700);
      if (subcategory) choose('SubcategorySelect', subcategory);
      choose('privacyPolicySelection', 'Yes'); await wait(900);
      set(one('input[placeholder="Enter Privacy Policy URL"]'), privacyUrl);
      return all('select').map(s => s.selectedOptions[0]?.text);
    },

    // .../ageratings, only for an app where every content answer really is No. Ends at the preview; the IARC terms box
    // and Save come after it.
    async ageRatingAllNo() {
      one('input[name="question#1109"][value="2558"]').click(); await wait(3500); // app type: All Other App Types
      for (const e of all('input[type=radio]').filter(e => e.offsetParent && e.closest('label')?.innerText.trim() === 'No' && !e.checked)) { e.click(); await wait(200); }
      await wait(500);
      const answers = all('input[type=radio]:checked').map(e => e.closest('label')?.innerText.trim().slice(0, 19));
      later(button('he-button', 'Preview ratings'));
      return answers;
    },

    // .../listings?languageid=4. Step 1 adds a file input: upload the app's listing.json to it.
    listingInput() {
      const i = document.createElement('input');
      i.type = 'file'; i.id = 'agent-listing-file'; i.setAttribute('aria-label', 'Agent listing file');
      document.body.prepend(i);
      return one('#reservedTitleSelect').value; // the name customers see
    },
    // Step 2 fills in the text and saves. Upload the screenshot first, through the page's own file input.
    async listing() {
      const file = one('#agent-listing-file'), d = JSON.parse(await file.files[0].text());
      set(one('#description-required'), d.description); set(one('#shortDescription'), d.shortDescription);
      for (let n = 0; n < d.features.length; n++) {
        if (!document.querySelector('#feature-' + n)) { all('main he-button').find(b => b.textContent.trim() === 'Add more').click(); await wait(400); }
        set(one('#feature-' + n), d.features[n]); await wait(150);
      }
      const keywords = one('#search-terms he-select'), input = keywords.shadowRoot.querySelector('#input');
      for (const word of d.keywords) {
        input.focus(); put(input, word); input.dispatchEvent(new Event('input', { bubbles: true, composed: true })); await wait(200);
        input.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', code: 'Enter', keyCode: 13, bubbles: true, composed: true })); await wait(400);
      }
      input.blur(); file.remove(); await wait(2000);
      need(one('#reservedTitleSelect').value, 'No product name chosen');
      need(one('#description-required').value === d.description && one('#shortDescription').value === d.shortDescription, 'Text was not kept');
      need(d.features.every((x, n) => one('#feature-' + n).value === x) && keywords.value === d.keywords.join(','), 'Features or keywords were not kept');
      later(button('button[type=submit]', 'Save'));
      return 'saving';
    },

    // .../packages, after both uploads and a page reload.
    savePackages() {
      const files = (document.body.innerText.match(/browse your files[\s\S]*?Device family/) || [''])[0];
      const ticked = all('he-checkbox').filter(e => e.checked).map(e => e.innerText.trim());
      need(/x64\.msixupload/.test(files) && /arm64\.msixupload/.test(files), 'Both packages are not listed');
      need(!/error|Uploading|Analyzing|Validating|didn.t finish|taking a long time/i.test(files), 'Still processing: wait, reload, try again');
      need(ticked.some(t => /Desktop/.test(t)), 'Windows 10/11 Desktop is not ticked: PC users would not get the app');
      need(!ticked.some(t => /Xbox|Mobile|Team|Mixed/.test(t)), 'A device family other than Desktop is ticked');
      const save = one('input[value=Save]'); need(!save.disabled, 'Save is greyed out: reload the page');
      later(save);
      return ticked;
    },

    // .../managelanguages?producttype=app: keeps only English (United States), then press Save.
    async keepOnlyEnglish() {
      const top = e => e.getBoundingClientRect().top + scrollY;
      const english = all('main *').find(e => !e.children.length && e.textContent.trim() === 'English (United States)');
      need(english, 'No English (United States) listing');
      const y = top(english); let removed = 0;
      for (const e of all('[data-l10n-key="appsubmission_manage_languages_remove"]').filter(e => Math.abs(top(e) - y) > 25)) { e.click(); removed++; await wait(120); }
      return removed;
    },

    // .../options, with restrictedCapabilities from the app's listing.json.
    options(reasons) {
      const boxes = all('textarea').filter(e => e.offsetParent), names = Object.keys(reasons);
      need(boxes.length === names.length, `${boxes.length} reasons asked, ${names.length} given`);
      for (const box of boxes) {
        let around = box, name; // the closest text that names exactly one capability belongs to this box
        while (around && !name) { const hits = names.filter(n => around.innerText?.includes(n)); if (hits.length > 1) break; name = hits[0]; around = around.parentElement; }
        if (!name && names.length === 1) name = names[0];
        need(name, 'Cannot tell which capability a box is for: fill it in by hand');
        need(reasons[name].length <= 500, name + ' reason is over 500 characters');
        set(box, reasons[name]);
      }
      later(button('button', 'Save'));
      return boxes.map(b => b.value.slice(0, 40));
    },

    // .../overview. Submits only when all six sections are Complete and both packages are Validated.
    submit() {
      const text = document.body.innerText, count = r => (text.match(r) || []).length;
      need(!/Incomplete|Not started/.test(text) && count(/\bComplete\b/g) === 6, 'A section is not Complete');
      need(count(/Validated/g) === 2, 'Both packages are not Validated');
      later(button('he-button', 'Submit for certification'));
      return 'submitting';
    },
    status: () => document.title + ': ' + (document.body.innerText.match(/In (draft|certification|the Store)/) || ['unknown'])[0],
  };
})();
