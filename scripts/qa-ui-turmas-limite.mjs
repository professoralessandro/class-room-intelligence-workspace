// QA visual CRI-015 -- quantidade de alunos na turma (limite ou ilimitada).
// Login ADMIN -> /app/aulas -> Turmas -> cria 1 turma ILIMITADA e 1 turma com
// LIMITE 1 -> confere o card (Vagas ilimitadas / Limite: 1 · 1 vaga) ->
// abre a turma com limite, matricula 1 aluno e confere o alerta "Turma lotada"
// + botao Matricular desabilitado nos demais.
export default async function run(page) {
  const out = {};
  const email = process.env.QA_EMAIL;
  const senha = process.env.QA_SENHA;

  await page.waitForSelector('input[type=email], input[name=email], #email', { timeout: 20000 });
  await page.fill('input[type=email], input[name=email], #email', email);
  await page.fill('input[type=password], #senha', senha);
  await page.click('button[type=submit]');
  await page.waitForURL(/\/app\//, { timeout: 20000 }).catch(() => {});
  await page.waitForTimeout(500);

  await page.locator('nav a', { hasText: /^\s*Aulas\s*$/ }).first().click();
  await page.waitForTimeout(1500);
  await page.getByRole('button', { name: /^\s*Turmas\s*$/i }).first().click({ timeout: 20000 });
  await page.waitForSelector('.grupo-curso, .vazio', { timeout: 20000 });
  await page.waitForTimeout(600);

  const sufixo = String(Date.now()).slice(-6);
  const nomeIlim = `Turma Ilimitada QA ${sufixo}`;
  const nomeLim = `Turma Limite QA ${sufixo}`;

  async function abrirNova() {
    await page.evaluate(() => {
      const b = [...document.querySelectorAll('button')].find((x) => /Nova turma/i.test(x.innerText) && !x.closest('.drawer'));
      if (b) b.click();
    });
    await page.waitForSelector('.drawer-estreito', { timeout: 10000 });
    await page.waitForTimeout(300);
    const d = page.locator('.drawer-estreito');
    const sel = d.locator('select');
    const primeiroCurso = await sel.locator('option').nth(1).innerText();
    await sel.selectOption({ label: primeiroCurso.trim() });
    return { d, primeiroCurso: primeiroCurso.trim() };
  }

  // 1) turma ILIMITADA (padrao: checkbox marcado)
  let ctx = await abrirNova();
  out.ilimitadaPadraoMarcada = await ctx.d.locator('input[type=checkbox]').isChecked();
  await ctx.d.locator('input[placeholder*="Turma da Manha"]').fill(nomeIlim);
  await ctx.d.getByRole('button', { name: /Criar turma/i }).click({ timeout: 20000 });
  await page.waitForSelector('.drawer-estreito', { state: 'detached', timeout: 20000 }).catch(() => {});
  await page.waitForTimeout(800);

  // 2) turma com LIMITE 1 (desmarca ilimitada e informa 1)
  ctx = await abrirNova();
  await ctx.d.locator('input[type=checkbox]').uncheck();
  await page.waitForTimeout(200);
  const campoLimite = ctx.d.locator('input[type=number][aria-label="Quantidade maxima de alunos"]');
  out.temCampoLimite = (await campoLimite.count()) > 0;
  await campoLimite.fill('1');
  await ctx.d.locator('input[placeholder*="Turma da Manha"]').fill(nomeLim);
  await ctx.d.getByRole('button', { name: /Criar turma/i }).click({ timeout: 20000 });
  await page.waitForSelector('.drawer-estreito', { state: 'detached', timeout: 20000 }).catch(() => {});
  await page.waitForTimeout(900);

  const cardIlim = await page.locator('.turma-card', { hasText: nomeIlim }).innerText().catch(() => '');
  const cardLim = await page.locator('.turma-card', { hasText: nomeLim }).innerText().catch(() => '');
  out.cardIlimitada = cardIlim.replace(/\s+/g, ' ').slice(0, 200);
  out.cardLimite = cardLim.replace(/\s+/g, ' ').slice(0, 200);

  // 3) abre a turma com limite, matricula o primeiro aluno livre e confere o bloqueio
  await page.locator('.turma-card', { hasText: nomeLim }).getByRole('button', { name: /Alunos/i }).click();
  await page.waitForTimeout(1000);
  const livre = page.locator('.elegivel:not(.bloqueado) button', { hasText: /Matricular/i }).first();
  out.temAlunoLivre = (await livre.count()) > 0;
  if (out.temAlunoLivre) {
    await livre.click();
    await page.waitForTimeout(1200);
  }
  out.alertaLotada = (await page.locator('.drawer .alert-erro').innerText().catch(() => '')).replace(/\s+/g, ' ').slice(0, 200);
  out.botoesMatricularHabilitados = await page.locator('.drawer .elegivel button:not([disabled])', { hasText: /Matricular/i }).count();
  out.qtdBloqueados = await page.locator('.drawer .elegivel.bloqueado').count();

  return out;
}
