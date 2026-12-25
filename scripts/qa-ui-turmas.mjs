// QA visual CRI-014 -- Turmas na rota /app/aulas.
// Login ADMIN -> /app/aulas -> botao "Turmas" -> cria 2 turmas no mesmo curso
// (Manha e Noite) -> abre a turma Manha -> matricula um aluno -> abre a turma
// Noite -> confere que o mesmo aluno aparece BLOQUEADO ("ja esta em").
export default async function run(page) {
  const out = {};
  const email = process.env.QA_EMAIL;
  const senha = process.env.QA_SENHA;

  await page.waitForSelector('input[type=email], input[name=email], #email', { timeout: 20000 });
  await page.fill('input[type=email], input[name=email], #email', email);
  await page.fill('input[type=password], #senha', senha);
  await page.click('button[type=submit]');
  await page.waitForURL(/\/app\//, { timeout: 20000 }).catch(() => { });
  await page.waitForTimeout(500);

  await page.locator('nav a', { hasText: /^\s*Aulas\s*$/ }).first().click();
  await page.waitForSelector('h1', { timeout: 15000 });
  await page.waitForTimeout(500);

  const btnTurmas = page.getByRole('button', { name: /^\s*Turmas\s*$/i });
  out.temBotaoTurmas = (await btnTurmas.count()) > 0;
  await btnTurmas.first().click({ timeout: 20000 });
  await page.waitForSelector('.grupo-curso, .vazio', { timeout: 20000 });
  await page.waitForTimeout(600);
  out.titulo = (await page.locator('h1').first().innerText()).trim();

  const sufixo = String(Date.now()).slice(-6);
  const nomeManha = `Turma Manha QA ${sufixo}`;
  const nomeNoite = `Turma Noite QA ${sufixo}`;

  // pega um curso do select (o primeiro)
  async function criarTurma(nome, turno) {
    // Botao "Nova turma" do cabecalho da tela de Turmas (o primeiro da pagina).
    await page.evaluate(() => {
      const b = [...document.querySelectorAll('button')].find((x) => /Nova turma/i.test(x.innerText) && !x.closest('.drawer'));
      if (b) b.click();
    });
    await page.waitForSelector('.drawer-estreito', { timeout: 10000 });
    const d = page.locator('.drawer-estreito');
    const sel = d.locator('select');
    // O option usa [ngValue] (Angular): seleciona pelo TEXTO, nao pelo value.
    const primeiroCurso = await sel.locator('option').nth(1).innerText();
    await sel.selectOption({ label: primeiroCurso.trim() });
    await d.locator('input[placeholder*="Turma da Manha"]').fill(nome);
    await d.locator('input[placeholder*="Manha /"]').fill(turno);
    await d.getByRole('button', { name: /Criar turma/i }).click({ timeout: 20000 });
    await page.waitForSelector('.drawer-estreito', { state: 'detached', timeout: 20000 }).catch(() => {});
    await page.waitForTimeout(600);
    return primeiroCurso.trim();
  }

  out.cursoUsado = await criarTurma(nomeManha, 'Manha');
  await criarTurma(nomeNoite, 'Noite');

  const grupos = await page.locator('.grupo-curso').allInnerTexts();
  const g = grupos.find((t) => t.includes(nomeManha));
  out.cursoCom2Turmas = !!g && g.includes(nomeNoite);
  out.grupoTexto = g ? g.replace(/\s+/g, ' ').slice(0, 220) : null;

  // abre a turma da manha e matricula o primeiro aluno livre
  const cardManha = page.locator('.turma-card', { hasText: nomeManha });
  await cardManha.getByRole('button', { name: /Alunos/i }).click();
  await page.waitForTimeout(900);
  const elegiveis = page.locator('.elegivel');
  out.qtdElegiveis = await elegiveis.count();
  const livre = page.locator('.elegivel:not(.bloqueado) button', { hasText: /Matricular/i }).first();
  out.temLivre = (await livre.count()) > 0;
  let alunoMatriculado = null;
  if (out.temLivre) {
    alunoMatriculado = (await page.locator('.elegivel:not(.bloqueado) strong').first().innerText()).trim();
    await livre.click();
    await page.waitForTimeout(1200);
  }
  out.alunoMatriculado = alunoMatriculado;
  await page.locator('.drawer button[aria-label="Fechar"]').first().click();
  await page.waitForTimeout(400);

  // abre a turma da noite: o mesmo aluno deve aparecer BLOQUEADO
  const cardNoite = page.locator('.turma-card', { hasText: nomeNoite });
  await cardNoite.getByRole('button', { name: /Alunos/i }).click();
  await page.waitForTimeout(900);
  const bloqueados = await page.locator('.elegivel.bloqueado').allInnerTexts();
  out.qtdBloqueados = bloqueados.length;
  out.alunoBloqueadoNaNoite = !!alunoMatriculado && bloqueados.some((t) => t.includes(alunoMatriculado));
  out.textoBloqueio = bloqueados.find((t) => alunoMatriculado && t.includes(alunoMatriculado))?.replace(/\s+/g, ' ') ?? null;

  return out;
}
