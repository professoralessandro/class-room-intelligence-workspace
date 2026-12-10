// E2E da feature CRI-008 "tema escuro".
// Verifica: alternancia, persistencia (recarregar continua escuro), opcao
// "Sistema" (segue prefers-color-scheme), contraste real (fundo/texto), e que
// nenhuma area fica branca no escuro.
export default async function run(page) {
  const out = { errosConsole: [] };
  page.on('console', (m) => { if (m.type() === 'error') out.errosConsole.push(m.text()); });
  page.on('requestfailed', (r) => out.errosConsole.push('FAILED ' + r.url()));

  const BASE = 'http://localhost:4300';
  const tema = () => page.evaluate(() => document.documentElement.dataset.theme);
  const cores = () => page.evaluate(() => {
    const css = getComputedStyle(document.documentElement);
    const canvas = css.getPropertyValue('--canvas').trim();
    const surface = css.getPropertyValue('--surface').trim();
    const ink = css.getPropertyValue('--ink').trim();
    const card = document.querySelector('.card');
    const sidebar = document.querySelector('.sidebar');
    return {
      canvas, surface, ink,
      bodyBg: getComputedStyle(document.body).backgroundColor,
      cardBg: card ? getComputedStyle(card).backgroundColor : null,
      sidebarBg: sidebar ? getComputedStyle(sidebar).backgroundColor : null,
      cardTexto: card ? getComputedStyle(card).color : null,
    };
  });
  // Elementos com fundo praticamente BRANCO (indicios de cor fixa que quebrou).
  const brancos = () => page.evaluate(() => {
    const ehBranco = (c) => /rgba?\(\s*2[45]\d,\s*2[45]\d,\s*2[45]\d/.test(c) || c === 'rgb(255, 255, 255)';
    return [...document.querySelectorAll('.card, li, .vazio, .skeleton, aside, .evento, .detalhe')]
      .filter((el) => ehBranco(getComputedStyle(el).backgroundColor))
      .slice(0, 8)
      .map((el) => el.className);
  });

  // ---------- login ----------
  await page.goto(BASE + '/login');
  await page.getByPlaceholder('voce@escola.com').fill('admin@classroom.local');
  await page.getByPlaceholder('Sua senha').fill('ClassRoom-Admin-2026!');
  await page.getByRole('button', { name: /entrar/i }).click();
  await page.waitForURL(/app/, { timeout: 15000 }).catch(() => {});

  // ---------- padrao: claro ----------
  await page.goto(BASE + '/app/projetos');
  await page.waitForTimeout(2000);
  out.temaInicial = await tema();
  out.coresClaras = await cores();

  // ---------- alternar para escuro ----------
  const botao = page.locator('.tema button').first();
  out.rotuloInicial = await botao.innerText();
  await botao.click();
  await page.waitForTimeout(300);
  out.opcoesMenu = await page.locator('.tema-menu button').allInnerTexts();
  await page.locator('.tema-menu button', { hasText: 'Escuro' }).click();
  await page.waitForTimeout(700);

  out.temaEscuro = await tema();
  out.coresEscuras = await cores();
  out.rotuloDepois = await botao.innerText();
  out.localStorageTema = await page.evaluate(() => localStorage.getItem('cri.tema'));
  out.brancosNoEscuro = await brancos();
  await page.screenshot({ path: 'scripts/frontend/qa-cri008-projetos-escuro.png', fullPage: false });

  // ---------- persistencia: recarrega e continua escuro ----------
  await page.reload();
  await page.waitForTimeout(1500);
  out.temaAposReload = await tema();

  // ---------- outras telas no escuro ----------
  await page.goto(BASE + '/app/aulas');
  await page.waitForTimeout(1800);
  out.aulasEscuroBg = await cores();
  await page.screenshot({ path: 'scripts/frontend/qa-cri008-aulas-escuro.png', fullPage: false });

  await page.goto(BASE + '/app/calendario');
  await page.waitForTimeout(1800);
  out.brancosCalendario = await brancos();
  await page.screenshot({ path: 'scripts/frontend/qa-cri008-calendario-escuro.png', fullPage: false });

  // ---------- opcao Sistema: SO em claro => tema claro ----------
  await page.emulateMedia({ colorScheme: 'light' });
  await botao.click();
  await page.waitForTimeout(250);
  await page.locator('.tema-menu button', { hasText: 'Sistema' }).click();
  await page.waitForTimeout(500);
  out.sistemaComSOClaro = await tema();

  // SO passa para escuro: a tela acompanha SEM recarregar (requisito do "noturno").
  await page.emulateMedia({ colorScheme: 'dark' });
  await page.waitForTimeout(600);
  out.sistemaComSOEscuro = await tema();

  // ---------- voltar ao claro e conferir o menu marca a opcao ----------
  await page.emulateMedia({ colorScheme: 'light' });
  await botao.click();
  await page.waitForTimeout(250);
  await page.locator('.tema-menu button', { hasText: 'Claro' }).click();
  await page.waitForTimeout(400);
  out.temaFinal = await tema();

  return out;
}
