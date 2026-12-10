// QA visual da tela de Projetos (vitrine de curso).
// Uso: node <skill>/browser.mjs http://localhost:4210 --script ./scripts/qa-vitrine.mjs
export default async function run(page, ui) {
  // 1) Login
  await page.goto('http://localhost:4210/login');
  await page.waitForSelector('input[type=email], input[formcontrolname=email], form', { timeout: 20000 });
  const snap = await ui.snapshot();
  const emailRef = snap.match(/@(e\d+) (?:textbox|input)[^\n]*/i)?.[1];
  const senhaRef = [...snap.matchAll(/@(e\d+) (?:textbox|input)[^\n]*/gi)].map((m) => m[1])[1];

  // Fallback: preencher por seletor se o snapshot nao der refs.
  const inputs = page.locator('form input');
  await inputs.nth(0).fill('admin@classroom.local');
  await inputs.nth(1).fill('ClassRoom-Admin-2026!');
  await page.locator('form button[type=submit]').first().click();

  await page.waitForURL(/\/inicio|\/projetos/, { timeout: 20000 }).catch(() => { });
  await page.goto('http://localhost:4210/projetos');
  await page.waitForSelector('article.curso', { timeout: 20000 });

  const cards = await page.evaluate(() =>
    [...document.querySelectorAll('article.curso')].map((c) => ({
      texto: c.innerText.replace(/\s+/g, ' ').trim(),
      corCard: getComputedStyle(c).getPropertyValue('--cor-curso').trim(),
      capa: c.querySelector('.capa')?.getAttribute('style') ?? '',
      capaCheia: !!c.querySelector('.img, img.capa-img'),
      estrelas: c.querySelector('.estrelas')?.getAttribute('style') ?? '',
    })),
  );

  // 2) Abrir o formulario de edicao do primeiro curso e conferir a vitrine.
  await page.locator('article.curso .editar-curso').first().click();
  await page.waitForSelector('aside.drawer', { timeout: 10000 });
  const form = await page.evaluate(() => {
    const d = document.querySelector('aside.drawer');
    return {
      preco: d.querySelector('#preco')?.value,
      cor: d.querySelector('#cor')?.value,
      paleta: d.querySelectorAll('.amostra').length,
      temCapaCampo: !!d.querySelector('.capa-campo'),
    };
  });

  await page.screenshot({ path: 'scripts/qa-vitrine.png', fullPage: false });
  return { cards, form, erroLogin: emailRef && senhaRef ? null : 'refs-login-nao-encontradas' };
}
