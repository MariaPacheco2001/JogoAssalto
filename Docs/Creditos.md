# Créditos

Equipa: Rita e Maria. Plataforma e motor: Unity (Built-In, shader Standard e shaders próprios).

## Recursos de terceiros (todos CC0, domínio público)

| Recurso | Autor e licença | Onde está no projeto | Usado em |
| --- | --- | --- | --- |
| Texturas de tijolo, betão, betão do chão, asfalto, madeira e chapa | ambientCG (ambientcg.com), CC0 | `Art/Texturas/*-cor.jpg`, `*-relevo.jpg` | Pátio, armazém, estantes e cobertura; base dos blocos de betão gerados |
| Car Kit 3.1: carrinha (`van`) | Kenney (kenney.nl), CC0 | `Modelos/Carrinha/` | Carrinha do jogador |
| Car Kit 3.1: caixa de cartão (`box`), cone (`cone`), pneu (`debris-tire`) | Kenney (kenney.nl), CC0 | `Modelos/Adereços Kenney/` (usa a textura `colormap.png` da carrinha) | Caixas empilhadas no Cais e no Escritório, cones junto ao empilhador, pilha de pneus na Oficina C |
| Universal Animation Library (personagem e animações) | Quaternius (quaternius.com), CC0 | `Modelos/Vigilante/` | Vigilantes |
| Efeitos sonoros | Pixabay, licença Pixabay | `Audio/Efeitos/` | Sons do jogo |

As licenças originais estão nos pacotes descarregados (`Assets_descarregados/kenney_car-kit/License.txt` e o pacote da Quaternius).

## Feito no projeto

- Música dos vídeos: original, criada para o projeto
- **Shaders:** `Art/Triplanar.shader`, `Art/ChaoArmazem.shader` (chão do armazém com mapa de sujidade) e `Art/ParedeDuasFaixas.shader` (blocos em baixo e chapa ondulada ou blocos pintados em cima).
- **Texturas geradas por código** a partir das texturas ambientCG ou de raiz, em `Art/Texturas/`:
  - blocos de betão e blocos pintados (`blocos-*`);
  - faixa amarela e preta (`faixa-seguranca-cor`);
  - portão seccional, porta de aço e porta blindada (`portao-*`, `porta-aco-*`, `porta-blindada-*`);
  - mapa de sujidade com manchas de óleo e marcas de pneus (`sujidade-armazem`);
  - pictogramas sem texto (`picto-*`).
- **Materiais da decoração** em `Art/Cenário/`.
- **Modelos feitos com formas simples** em `Modelos/Cenário/`: empilhador, paletes, barris, calhas de cabos, condutas, tubagens, suportes das câmaras, extintores, placas, quadros de avisos e aros das portas.
- O resto do cenário, os controladores e a interface também foram feitos no projeto. Não foi importado nenhum pacote da Asset Store.
