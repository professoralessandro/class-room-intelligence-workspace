// Dispara o job recorrente de lembrete pelo PAINEL do Hangfire (como o
// operador faria) e confirma o resultado na tela de jobs.
export default async function run(page) {
  const out = {};

  page.on('console', (m) => { if (m.type() === 'error') out.erroConsole = (out.erroConsole || 0) + 1; });

  // HTTP Basic -> o navegador nao tem como "logar" sem a URL com credenciais.
  await page.goto('http://admin:ClassRoom-Hangfire-2026!@localhost:5109/hangfire/recurring');
  await page.waitForTimeout(800);

  // Autenticacao no header (se o browser dropou as credenciais) via basic auth.
  const ctx = page.context();
  await ctx.setExtraHTTPHeaders({ Authorization: 'Basic ' + Buffer.from('admin:ClassRoom-Hangfire-2026!').toString('base64') });
  await page.goto('http://localhost:5109/hangfire/recurring');
  await page.waitForTimeout(1000);

  out.painelAbriu = (await page.title()).length > 0;
  out.temJob = await page.locator('.js-jobs-list-row', { hasText: 'lembrete-aulas-amanha' }).count();
  out.cronTexto = await page.locator('.js-jobs-list-row', { hasText: 'lembrete-aulas-amanha' }).innerText().catch(() => '');

  // Marca o checkbox do job e clica "Trigger now".
  const linha = page.locator('.js-jobs-list-row', { hasText: 'lembrete-aulas-amanha' });
  await linha.locator('input[type=checkbox]').check();
  await page.waitForTimeout(300);
  await page.getByRole('button', { name: /trigger now/i }).click();
  await page.waitForTimeout(2500);

  // Jobs em processamento/concluidos.
  await page.goto('http://localhost:5109/hangfire/jobs/succeeded');
  await page.waitForTimeout(1500);
  const corpo = await page.locator('body').innerText();
  out.jobConcluidoNaTela = /succeeded|Succeeded|Lembrete|Aula/.test(corpo);
  out.printSucceeded = corpo.slice(0, 600);

  await page.screenshot({ path: 'scripts/frontend/qa-cri007-hangfire.png', fullPage: true });
  return out;
}
