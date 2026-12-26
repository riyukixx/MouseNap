# Regras que valem sempre

- **Nunca tocar no processo do jogo.** Nada de abrir, ler memória, injetar ou capturar teclado. A detecção usa só janelas visíveis e o caminho do executável, por causa de Vanguard, BattlEye e Gamers Club.
- **Não testar gravação no mouse durante uma partida.** `mousenap-cli status` e `jogos` só leem e podem rodar a qualquer hora.
- **Enviar só comandos que o Aurora envia.** Nunca comandos de firmware, bootloader ou pareamento.
- **Gravar só na mudança de estado**, e só se o mouse já não estiver no estado certo. A configuração fica na memória do mouse.
- **Conferir lendo de volta.** Um comando só conta como aplicado se a leitura seguinte confirmar.
- **Não modificar o LAMZU Aurora.** O app é separado, então uma atualização do Aurora não o quebra.
- **Medir sem gastar.** Com o mouse em uso, a bateria é lida uma vez por minuto. Parado, só para saber se ele foi desligado: aos 75 segundos, aos 7 minutos e depois a cada 15.
- **Não inventar estimativa.** Duração e gasto só aparecem depois de 5% de queda e 1 hora de uso. Antes disso é "medindo", ou um teto se já houver 2 horas.
- **O instalador não leva nada do dono.** Só `config-padrao.ini` vai dentro dele; escolhas e histórico, nunca.
- **A janela é para leigos.** Sem siglas onde der, sem digitar nome de programa, e cada clique salva sozinho.
- **Tudo em duas línguas.** Texto novo na janela, na bandeja ou no instalador leva português e inglês juntos. Registro, console e nomes do `config.ini` ficam em português.
- **Imagens só do próprio PC.** Capas vêm do cache da Steam e ícones do arquivo do jogo no disco. O app não acessa a internet.
- **Na dúvida, economizar.** Ao sair ou desligar o PC, o modo competitivo é desligado e o polling fica no valor de fora do jogo.
