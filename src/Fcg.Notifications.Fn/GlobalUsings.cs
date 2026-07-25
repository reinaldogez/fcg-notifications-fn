// No serviço antecessor, comando e handler dividiam o mesmo espaço de nomes por
// funcionalidade. Aqui os dois grupos vivem em espaços de nomes irmãos, e o corpo dos
// handlers é cópia byte-idêntica do original — sem diretiva de uso própria. A diretiva
// global reconcilia a separação sem tocar esses corpos, que são a prova de que a
// herança preservou o comportamento.
global using Fcg.Notifications.Fn.Commands;
