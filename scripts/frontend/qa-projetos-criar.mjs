// Cria um curso pela UI com resumo, categoria, carga e equipe; confere a
// vitrine (card, filtro, detalhe) e o campo de carga na aula.
export default async function run(page, ui) {
  const out = {};

  await page.goto('http://localhost:4300/login');
  await page.getByPlaceholder('voce@escola.com').fill('admin@classroom.local');
  await page.getByPlaceholder('Sua senha').fill('ClassRoom-Admin-2026!');
  await page.getByRole('button', { name: /entrar/i }).click();
  await page.waitForURL(/app/, { timeout: 15000 }).catch(() => { });

  await page.goto('http://localhost:4300/app/projetos');
  await page.waitForTimeout(2500);

  const nome = 'Curso QA ' + Date.now().toString().slice(-6);
  await page.getByRole('button', { name: /novo curso/i }).click();
  await page.waitForTimeout(500);
  // type(), nao fill(): o form do Angular le do evento input do usuario.
  const digitar = async (sel, texto) => { await page.locator(sel).click(); await page.locator(sel).pressSequentially(texto); };
  await digitar('#nome', nome);
  await digitar('#resumo', 'Resumo curto que aparece no card.');
  await digitar('#desc', 'Descricao completa do curso de QA.');
  await digitar('#categoria', 'qa categoria');
  await digitar('#carga', '12.5');
  await digitar('#preco', '150');

  out.colegasDisponiveis = await page.locator('.lista-check li').count();
  if (out.colegasDisponiveis > 0) await page.locator('.lista-check input[type=checkbox]').first().check();

  await page.screenshot({ path: 'scripts/frontend/qa-projetos-form.png' });
  await page.getByRole('button', { name: /criar curso/i }).click();
  await page.waitForTimeout(2500);

  out.chips = await page.locator('.chip').allInnerTexts();
  out.cards = await page.locator('article.curso').count();
  out.catBadges = await page.locator('.selo-categoria').allInnerTexts();
  out.teamTexts = await page.locator('.equipe').allInnerTexts();
  out.resumos = await page.locator('article.curso .descricao').allInnerTexts();
  await page.screenshot({ path: 'scripts/frontend/qa-projetos-vitrine.png', fullPage: true });

  // Filtra pela categoria criada.
  const chip = page.locator('.chip', { hasText: /QA Categoria/i }).first();
  if (await chip.count()) {
    await chip.click();
    await page.waitForTimeout(1500);
    out.cardsFiltrados = await page.locator('article.curso').count();
    out.chipAtivo = await page.locator('.chip.ativa').innerText();
  }

  // Detalhe do curso criado.
  const card = page.locator('article.curso', { hasText: nome }).first();
  if (await card.count()) {
    await card.click();
    await page.waitForTimeout(1500);
    out.detalheMetas = await page.locator('.metas').first().innerText();
    out.detalheEquipe = await page.locator('.lista-professores').first().innerText();
    await page.screenshot({ path: 'scripts/frontend/qa-projetos-detalhe.png', fullPage: true });
  }

  // Aula: o campo de carga aparece no formulario.
  await page.goto('http://localhost:4300/app/aulas');
  await page.waitForTimeout(2500);
  const novaAula = page.getByRole('button', { name: /nova aula/i });
  if (await novaAula.count()) {
    await novaAula.click();
    await page.waitForTimeout(500);
    out.campoCargaAula = await page.locator('#carga-aula').count();
    out.labelsAula = await page.locator('#carga-aula').count()
      ? await page.locator('label[for=carga-aula]').innerText() : null;
  }

  return out;
}
