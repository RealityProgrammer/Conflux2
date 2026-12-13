import {
  DecoratorNode,
  type EditorConfig,
  type LexicalNode,
  type NodeKey,
  type SerializedLexicalNode,
  type Spread,
} from "lexical";
import type { ReactNode } from "react";
import Mention from "../Mention.tsx";

export type SerializedMentionUserNode = Spread<
  { userId: string; displayName: string | null },
  SerializedLexicalNode
>;

export class MentionUserDecoratorNode extends DecoratorNode<ReactNode> {
  __userId: string;
  __displayName: string | null;

  static getType(): string {
    return "mention-user-decorator";
  }

  static clone(node: MentionUserDecoratorNode): MentionUserDecoratorNode {
    return new MentionUserDecoratorNode(node.__userId, node.__displayName, node.__key);
  }

  constructor(userId: string, displayName: string | null = null, key?: NodeKey) {
    super(key);
    this.__userId = userId;
    this.__displayName = displayName;
  }

  createDOM(_config: EditorConfig): HTMLElement {
    const dom = document.createElement("span");
    dom.style.display = "inline-block";
    dom.contentEditable = "false";
    return dom;
  }

  updateDOM(): boolean {
    return false;
  }

  isInline(): boolean {
    return true;
  }

  isIsolated(): boolean {
    return true;
  }

  getTextContent(): string {
    return `:u${this.__userId}:`;
  }

  getTextContentSize(): number {
    return 3 + this.__userId.length;
  }

  decorate(): ReactNode {
    return <Mention userId={this.__userId} fallbackDisplayName={this.__displayName} />;
  }

  static importJSON(serializedNode: SerializedMentionUserNode): MentionUserDecoratorNode {
    return new MentionUserDecoratorNode(serializedNode.userId);
  }

  exportJSON(): SerializedMentionUserNode {
    return {
      type: MentionUserDecoratorNode.getType(),
      version: 1,
      userId: this.__userId,
      displayName: this.__displayName,
    };
  }
}

export function $createMentionUserNode(
  userId: string,
  displayName: string | null = null,
): MentionUserDecoratorNode {
  return new MentionUserDecoratorNode(userId, displayName);
}

export function $isMentionUserNode(node: LexicalNode | null | undefined): node is MentionUserDecoratorNode {
  return node instanceof MentionUserDecoratorNode;
}
